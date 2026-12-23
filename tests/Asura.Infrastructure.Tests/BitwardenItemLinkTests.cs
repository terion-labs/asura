using Asura.Application;

namespace Asura.Infrastructure.Tests;

public sealed class BitwardenItemLinkTests
{
    private const string UnitedStates = "https://vault.bitwarden.com";
    private const string Europe = "https://vault.bitwarden.eu";
    private const string Entry = "00000000-abcd-4000-a000-000000000001";
    private const string Route = "/#/vault?itemId=";
    private const string Link = UnitedStates + Route + Entry;

    [Theory]
    [InlineData(UnitedStates, "")]
    [InlineData(UnitedStates, "&action=view")]
    [InlineData(Europe, "")]
    [InlineData(Europe, "&action=view")]
    public void Web_vault_links_round_trip_to_a_minimal_view_link(string origin, string suffix)
    {
        Assert.True(BitwardenItemLink.TryParse(origin + Route + Entry + suffix, out var source, out var item));
        Assert.Equal(origin, source);
        Assert.Equal(Entry, item);
        var link = BitwardenItemLink.Create(source, item);
        Assert.NotNull(link);
        Assert.Equal(origin + Route + Entry, link.AbsoluteUri);
        Assert.Empty(link.Query);
    }

    [Theory]
    [InlineData("http://vault.bitwarden.com")]
    [InlineData("https://vault.bitwarden.com:443")]
    [InlineData("https://vault.bitwarden.com.")]
    [InlineData("https://vault.bitwarden.com@spoof.example")]
    [InlineData("https://user@vault.bitwarden.eu")]
    [InlineData("https://vault.bitwarden.eu.spoof.example")]
    [InlineData("https://spoof.example/?next=https://vault.bitwarden.com")]
    [InlineData("https://vault.bitwarden%2ecom")]
    [InlineData("https://vault.bitwarden.com/..")]
    [InlineData("https://vault.bitwarden.com/")]
    [InlineData(" https://vault.bitwarden.eu")]
    [InlineData("https://VAULT.BITWARDEN.COM")]
    public void Spoofed_or_noncanonical_origins_are_never_used_to_construct_a_destination(string origin)
    {
        Assert.Null(BitwardenItemLink.Create(origin, Entry));
        Assert.False(BitwardenItemLink.TryParse(origin + Route + Entry, out _, out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(Link + "&action=edit")]
    [InlineData(Link + "&action=clone")]
    [InlineData(Link + "&action=view&action=view")]
    [InlineData(Link + "&itemId=" + Entry)]
    [InlineData(Link + "&url=https://spoof.example")]
    [InlineData(Link + "#extra")]
    [InlineData(Link + "\n")]
    [InlineData(UnitedStates + "/#/vault?cipherId=" + Entry)]
    [InlineData(UnitedStates + "/vault?itemId=" + Entry)]
    [InlineData(UnitedStates + "/#/vault?itemId%3D" + Entry)]
    public void Pasted_links_reject_other_actions_duplicate_parameters_and_alternate_routes(string? link)
    {
        Assert.False(BitwardenItemLink.TryParse(link, out var source, out var item));
        Assert.Empty(source);
        Assert.Empty(item);
    }

    [Theory]
    [InlineData("")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("00000000abcd4000a000000000000001")]
    [InlineData("{" + Entry + "}")]
    [InlineData(" " + Entry)]
    [InlineData(Entry + " ")]
    [InlineData(Entry + "&action=edit")]
    [InlineData("00000000-abcd-4000-a000-00000000000x")]
    public void Item_must_be_an_exact_nonempty_dashed_uuid(string item)
    {
        Assert.Null(BitwardenItemLink.Create(UnitedStates, item));
        Assert.False(BitwardenItemLink.TryParse(UnitedStates + Route + item, out _, out _));
    }

    [Theory]
    [InlineData(CredentialFieldKind.Password)]
    [InlineData(CredentialFieldKind.OneTimeCode)]
    public async Task Bitwarden_accepts_registration_but_never_launches_a_tool_or_reads_a_field(CredentialFieldKind field)
    {
        var reader = new CredentialFieldReader(_ => throw new InvalidOperationException(), TimeSpan.FromSeconds(1));
        var request = new CredentialFieldRequest(CredentialFieldProvider.Bitwarden, field, Europe, Entry);
        Assert.True(reader.IsAvailable(request.Provider));
        Assert.True(reader.CanRead(request));
        Assert.False(reader.CanRead(request with { Source = "https://vault.bitwarden.eu.spoof.example" }));
        Assert.False(reader.CanRead(request with { Entry = Entry + "&action=edit" }));
        Assert.Null(await reader.ReadAsync(request, null, CancellationToken.None));
        using var unexpected = SecretMaterial.CopyFrom("fixture"u8);
        Assert.Null(await reader.ReadAsync(request, unexpected, CancellationToken.None));
        Assert.False(unexpected.IsDisposed);
    }
}
