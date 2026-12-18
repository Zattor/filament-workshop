namespace FilamentWorkshop.Core.Accounts;

public interface IInvitationRepository
{
    Task<Invitation?> FindByTokenHashAsync(string tokenHash);

    Task AddAsync(Invitation invitation);

    Task MarkRedeemedAsync(Invitation invitation, DateTimeOffset redeemedAt);

    Task RemoveAllAsync();
}

/// <summary>The accounts of the instance and the session of the person making the current request.</summary>
public interface IAccounts
{
    Task<bool> AnyExistAsync();

    /// <returns>The problems that kept the account from being created; none if it now exists.</returns>
    Task<IReadOnlyList<AccountProblem>> CreateAsync(NewAccount account, bool asOperator);

    Task<bool> IsOperatorAsync(Guid accountId);

    /// <summary>Signs the current device in; other devices of the account stay signed in.</summary>
    Task<SignInResult> SignInAsync(string email, string password);

    Task SignOutAsync();
}
