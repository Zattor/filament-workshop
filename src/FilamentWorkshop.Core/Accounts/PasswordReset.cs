namespace FilamentWorkshop.Core.Accounts;

/// <summary>
/// A reset link (Rücksetzlink): lets whoever holds it set a new password for one account, once.
/// The operator creates it and passes it on; a newer one for the same account replaces it.
/// Only the hash of its token is kept.
/// </summary>
public sealed class PasswordReset
{
    public static readonly TimeSpan Validity = TimeSpan.FromHours(24);

    public Guid Id { get; init; }

    public required Guid AccountId { get; init; }

    public required string TokenHash { get; init; }

    public required DateTimeOffset ExpiresAt { get; init; }

    public DateTimeOffset? UsedAt { get; set; }

    public PasswordResetState StateAt(DateTimeOffset instant) =>
        UsedAt is not null ? PasswordResetState.Used
        : instant >= ExpiresAt ? PasswordResetState.Expired
        : PasswordResetState.Valid;
}

public enum PasswordResetState
{
    Valid,

    /// <summary>No reset link has this token; it may never have existed or have been replaced by a newer one.</summary>
    Unknown,
    Expired,
    Used,
}

/// <summary>
/// The outcome of setting a new password with a reset link: the password is changed only if the
/// link was valid and the new password had no problems.
/// </summary>
public sealed record PasswordResetResult(PasswordResetState LinkState, IReadOnlyList<AccountProblem> Problems)
{
    public bool Succeeded => LinkState == PasswordResetState.Valid && Problems.Count == 0;
}

/// <summary>A reset link just created for an account; its token cannot be recovered later.</summary>
public sealed record IssuedPasswordReset(string UserName, string Token);
