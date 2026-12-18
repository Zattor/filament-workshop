namespace FilamentWorkshop.Core.Accounts;

/// <summary>
/// An invitation (Einladung): a link that lets exactly one person create an account.
/// It is bound to no e-mail address. Only the hash of its token is kept.
/// </summary>
public sealed class Invitation
{
    public static readonly TimeSpan Validity = TimeSpan.FromDays(7);

    public Guid Id { get; init; }

    public required string TokenHash { get; init; }

    public required DateTimeOffset ExpiresAt { get; init; }

    public DateTimeOffset? RedeemedAt { get; set; }

    public InvitationState StateAt(DateTimeOffset instant) =>
        RedeemedAt is not null ? InvitationState.Redeemed
        : instant >= ExpiresAt ? InvitationState.Expired
        : InvitationState.Valid;
}

public enum InvitationState
{
    Valid,

    /// <summary>No invitation has this token; it may never have existed or be gone.</summary>
    Unknown,
    Expired,
    Redeemed,
}
