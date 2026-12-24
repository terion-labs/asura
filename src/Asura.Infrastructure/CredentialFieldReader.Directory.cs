using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Unicode;
using Asura.Application;

namespace Asura.Infrastructure;

public sealed partial class CredentialFieldReader
{
    private const int MaximumListingBytes = 8 * 1024 * 1024;
    private const int MaximumListingItems = 10_000;

    public async Task<CredentialDiscovery> DiscoverAsync(CredentialSearch search, SecretMaterial? unlock,
        SecretMaterial? code, SecretMaterial? session, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(search);
        token.ThrowIfCancellationRequested();
        try
        {
            return search.Provider switch
            {
                CredentialFieldProvider.Bitwarden =>
                    await DiscoverBitwardenAsync(search, unlock, code, session, token).ConfigureAwait(false),
                CredentialFieldProvider.KeePassBrowser when unlock is null && code is null =>
                    await DiscoverBrowserAsync(search, session, token).ConfigureAwait(false),
                CredentialFieldProvider.KeePassXc when session is null && code is null =>
                    await DiscoverDatabaseAsync(search, unlock, token).ConfigureAwait(false),
                CredentialFieldProvider.OnePassword when unlock is null && code is null && session is null =>
                    await DiscoverOnePasswordAsync(search, token).ConfigureAwait(false),
                _ => new(CredentialDiscoveryStatus.Unavailable, []),
            };
        }
        catch (Exception error) when (IsToolFailure(error))
        {
            token.ThrowIfCancellationRequested();
            return new(CredentialDiscoveryStatus.Unavailable, []);
        }
    }

    private async Task<CredentialDiscovery> DiscoverDatabaseAsync(CredentialSearch search,
        SecretMaterial? unlock, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(search.Source) || !IsDatabasePath(search.Source) || search.ByUrl)
        {
            return new(CredentialDiscoveryStatus.Unavailable, []);
        }

        if (_findExecutable(CredentialFieldProvider.KeePassXc) is not { } executable)
        {
            return new(CredentialDiscoveryStatus.MissingTool, []);
        }

        byte[] input = [];
        try
        {
            if (unlock is null || !TryDatabaseInput(search.Source, unlock, out input))
            {
                return new(CredentialDiscoveryStatus.UnlockFailed, []);
            }

            // "show" expands placeholders even in URL and UserName. Listing only
            // paths avoids accidentally reading a password from such a reference.
            var start = CreateStartInfo(executable);
            start.Environment["LANG"] = "en_US.UTF-8";
            foreach (var argument in new[] { "ls", "--quiet", "--recursive", "--flatten", search.Source })
            {
                start.ArgumentList.Add(argument);
            }

            return await CredentialTool.ExecuteAsync(start, input, _timeout, MaximumListingBytes,
                output => DatabasePaths(output.Span, search), token).ConfigureAwait(false)
                ?? new(CredentialDiscoveryStatus.UnlockFailed, []);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(input);
        }
    }

    private static CredentialDiscovery DatabasePaths(ReadOnlySpan<byte> output, CredentialSearch search)
    {
        if (!Utf8.IsValid(output) || !output.EndsWith("\n"u8))
        {
            return new(CredentialDiscoveryStatus.Unavailable, []);
        }

        var paths = new Dictionary<string, CredentialCandidate?>(StringComparer.Ordinal);
        foreach (var line in Encoding.UTF8.GetString(output).AsSpan().EnumerateLines())
        {
            if (line.IsEmpty || line.Length > 1024 || line[0] == '/' || line[^1] == '/')
            {
                continue;
            }

            var listed = line.ToString();
            var separator = listed.LastIndexOf('/');
            var title = listed[(separator + 1)..];
            // A bare title means "search every group" to KeePassXC. Anchor
            // root entries so a later move cannot redirect a reviewed lookup.
            var path = separator == -1 ? "/" + listed : listed;
            if (string.Equals(title, "[empty]", StringComparison.Ordinal) || !DirectoryText(path, 1024) || !IsEntryPath(listed)
                || search.Entry.Length != 0 && !string.Equals(search.Entry, path, StringComparison.Ordinal))
            {
                continue;
            }

            // The CLI resolves an ambiguous path to its first match. Withhold
            // every duplicate instead of letting a selection pick the wrong one.
            if (!paths.TryAdd(path, new(path, title)))
            {
                paths[path] = null;
            }

            if (paths.Count > MaximumListingItems)
            {
                return new(CredentialDiscoveryStatus.Unavailable, []);
            }
        }

        var matches = paths.Values.OfType<CredentialCandidate>()
            .Where(item => item.Entry.Contains(search.Query, StringComparison.OrdinalIgnoreCase));
        return new(CredentialDiscoveryStatus.Success, [.. matches], search.Source);
    }

    private static bool DirectoryText(string value, int limit) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= limit
        && !value.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format);
}
