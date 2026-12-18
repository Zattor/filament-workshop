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

public interface IPasswordResetRepository
{
    Task<PasswordReset?> FindByTokenHashAsync(string tokenHash);

    /// <summary>Adds the reset link and removes every unused one of the same account.</summary>
    Task ReplaceAsync(PasswordReset reset);

    Task MarkUsedAsync(PasswordReset reset, DateTimeOffset usedAt);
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

    /// <returns>Null if there is no such account (any more).</returns>
    Task<AccountListing?> FindAsync(Guid accountId);

    /// <returns>Null if no account has this user name; case does not matter.</returns>
    Task<AccountListing?> FindByUserNameAsync(string userName);

    /// <returns>Null before the first invitation is redeemed.</returns>
    Task<AccountListing?> FindOperatorAsync();

    /// <summary>
    /// Sets a new password without asking for the old one, lifts a lock after failed attempts and
    /// ends every session of the account.
    /// </summary>
    /// <returns>The problems that kept the password as it was; none if it is changed.</returns>
    Task<IReadOnlyList<AccountProblem>> ResetPasswordAsync(Guid accountId, string newPassword);

    /// <summary>Makes the account the operator and the operator until now an ordinary user.</summary>
    Task TransferOperatorAsync(Guid accountId);

    /// <summary>
    /// Deletes the account with everything that belongs to it alone, and so ends every session of it at once.
    /// Requests are not among them; they are settled before.
    /// </summary>
    Task DeleteAsync(Guid accountId);

    /// <summary>Every account but the given one, by user name alone; in no particular order.</summary>
    Task<IReadOnlyList<Friend>> ListFriendsAsync(Guid accountId);

    /// <summary>Signs the current device in; other devices of the account stay signed in.</summary>
    Task<SignInResult> SignInAsync(string email, string password);

    Task SignOutAsync();
}
