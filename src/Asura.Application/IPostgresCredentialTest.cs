using Asura.Core;

namespace Asura.Application;

/// <summary>One explicit foreground test against an unmodified, saved, direct PostgreSQL target.</summary>
public interface IPostgresCredentialTest
{
    PostgresCredentialTarget? Describe(DatabaseConnectionProfile profile, string panelBinding, long revision);

    /// <summary>
    /// The caller owns the material for the duration of this call. The driver checks authority
    /// again at authentication time. No password, connection or session is returned to the panel.
    /// </summary>
    Task<bool> TestAsync(
        PostgresCredentialTarget target,
        SecretMaterial password,
        Func<CancellationToken, ValueTask<bool>> isCurrent,
        CancellationToken cancellationToken);
}

public sealed record PostgresCredentialTarget(
    DatabaseConnectionProfile Profile,
    string Host,
    int Port,
    string Database,
    string Username,
    string PanelBinding,
    long Revision)
{
    public override string ToString() => nameof(PostgresCredentialTarget);
}
