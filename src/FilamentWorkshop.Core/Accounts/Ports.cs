namespace FilamentWorkshop.Core.Accounts;

public interface IInvitationRepository
{
    Task<Invitation?> FindByTokenHashAsync(string tokenHash);

    Task<Invitation?> FindAsync(Guid id);

    /// <summary>The invitations nobody has redeemed, expired ones included, the one expiring first on top.</summary>
    Task<IReadOnlyList<Invitation>> ListUnredeemedAsync();

    Task AddAsync(Invitation invitation);

    Task MarkRedeemedAsync(Invitation invitation, DateTimeOffset redeemedAt);

    Task RemoveAsync(Invitation invitation);

    Task RemoveAllAsync();
}

/// <summary>The accounts of the instance and the session of the person making the current request.</summary>
public interface IAccounts
{
    Task<bool> AnyExistAsync();

    /// <returns>The problems that kept the account from being created; none if it now exists.</returns>
    Task<IReadOnlyList<AccountProblem>> CreateAsync(NewAccount account, bool asOperator);

    Task<bool> IsOperatorAsync(Guid accountId);

    Task<IReadOnlyList<AccountListing>> ListAsync();

    /// <summary>Signs the current device in; other devices of the account stay signed in.</summary>
    Task<SignInResult> SignInAsync(string email, string password);

    Task SignOutAsync();
}
