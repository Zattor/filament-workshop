using FilamentWorkshop.Core.Circle;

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

    /// <returns>The user name of the operator, or null while no account exists.</returns>
    Task<string?> FindOperatorUserNameAsync();

    Task<OwnAccount> GetAsync(Guid accountId);

    /// <returns>The problems that kept the user name as it was; none if it is changed.</returns>
    Task<IReadOnlyList<AccountProblem>> ChangeUserNameAsync(Guid accountId, string userName);

    /// <returns>The problems that kept the e-mail address as it was; none if it is changed.</returns>
    Task<IReadOnlyList<AccountProblem>> ChangeEmailAsync(Guid accountId, string currentPassword, string email);

    /// <summary>
    /// Changes the password and ends every session of the account but the one making the request.
    /// </summary>
    /// <returns>The problems that kept the password as it was; none if it is changed.</returns>
    Task<IReadOnlyList<AccountProblem>> ChangePasswordAsync(Guid accountId, string currentPassword, string newPassword);

    Task<IReadOnlyList<AccountListing>> ListAsync();

    /// <summary>Every account but the given one, by user name alone; in no particular order.</summary>
    Task<IReadOnlyList<Friend>> ListFriendsAsync(Guid accountId);

    /// <summary>Signs the current device in; other devices of the account stay signed in.</summary>
    Task<SignInResult> SignInAsync(string email, string password);

    Task SignOutAsync();
}
