using FilamentWorkshop.Core.Accounts;
using FilamentWorkshop.Core.Circle;
using FilamentWorkshop.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SignInResult = FilamentWorkshop.Core.Accounts.SignInResult;

namespace FilamentWorkshop.Infrastructure.Accounts;

internal sealed class IdentityAccounts(UserManager<AppUser> users, SignInManager<AppUser> signIn, AppDbContext database) : IAccounts
{
    public Task<bool> AnyExistAsync() => users.Users.AnyAsync();

    public async Task<IReadOnlyList<AccountProblem>> CreateAsync(NewAccount account, bool asOperator)
    {
        var user = new AppUser { UserName = account.UserName, Email = account.Email, IsOperator = asOperator };
        var result = await users.CreateAsync(user, account.Password);
        return [.. result.Errors.Select(ToProblem).Distinct()];
    }

    public Task<bool> IsOperatorAsync(Guid accountId) =>
        users.Users.AnyAsync(user => user.Id == accountId && user.IsOperator);

    public Task<string?> FindOperatorUserNameAsync() =>
        users.Users.Where(user => user.IsOperator).Select(user => user.UserName).SingleOrDefaultAsync();

    public async Task<OwnAccount> GetAsync(Guid accountId)
    {
        var user = await FindAsync(accountId);
        return new OwnAccount(user.UserName!, user.Email!, user.IsOperator);
    }

    public async Task<IReadOnlyList<AccountProblem>> ChangeUserNameAsync(Guid accountId, string userName)
    {
        var user = await FindAsync(accountId);
        user.UserName = userName;
        return await SaveAsync(user);
    }

    public async Task<IReadOnlyList<AccountProblem>> ChangeEmailAsync(Guid accountId, string currentPassword, string email)
    {
        var user = await FindAsync(accountId);
        if (await CheckCurrentPasswordAsync(user, currentPassword) is { } problem)
        {
            return [problem];
        }

        user.Email = email;
        return await SaveAsync(user);
    }

    public async Task<IReadOnlyList<AccountProblem>> ChangePasswordAsync(Guid accountId, string currentPassword, string newPassword)
    {
        var user = await FindAsync(accountId);
        if (await CheckCurrentPasswordAsync(user, currentPassword) is { } problem)
        {
            return [problem];
        }

        // This gives the account a new security stamp, which no session issued before carries.
        var result = await users.ChangePasswordAsync(user, currentPassword, newPassword);
        if (result.Succeeded)
        {
            await signIn.RefreshSignInAsync(user);
        }

        return [.. result.Errors.Select(ToProblem).Distinct()];
    }

    public async Task<IReadOnlyList<AccountListing>> ListAsync() => await users.Users
        .Select(user => new AccountListing(user.Id, user.UserName!, user.Email!, user.IsOperator))
        .ToListAsync();

    public async Task<IReadOnlyList<Friend>> ListFriendsAsync(Guid accountId) => await users.Users
        .Where(user => user.Id != accountId)
        .Select(user => new Friend(user.Id, user.UserName!))
        .ToListAsync();

    public async Task<SignInResult> SignInAsync(string email, string password)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            return SignInResult.WrongCredentials;
        }

        var result = await signIn.PasswordSignInAsync(user, password, isPersistent: true, lockoutOnFailure: true);
        return result.Succeeded ? SignInResult.SignedIn
            : result.IsLockedOut ? SignInResult.LockedOut
            : SignInResult.WrongCredentials;
    }

    public Task SignOutAsync() => signIn.SignOutAsync();

    private async Task<AppUser> FindAsync(Guid accountId) =>
        await users.FindByIdAsync(accountId.ToString())
        ?? throw new InvalidOperationException($"There is no account {accountId}.");

    /// <summary>
    /// A wrong current password counts like a failed sign-in, so that an open device does not let
    /// anyone try passwords without end.
    /// </summary>
    /// <returns>Null if the password is the account's and the account is not locked.</returns>
    private async Task<AccountProblem?> CheckCurrentPasswordAsync(AppUser user, string password)
    {
        if (await users.IsLockedOutAsync(user))
        {
            return AccountProblem.TooManyAttempts;
        }

        if (await users.CheckPasswordAsync(user, password))
        {
            await users.ResetAccessFailedCountAsync(user);
            return null;
        }

        await users.AccessFailedAsync(user);
        return await users.IsLockedOutAsync(user) ? AccountProblem.TooManyAttempts : AccountProblem.CurrentPasswordWrong;
    }

    /// <summary>
    /// Saves the account without touching its sessions: every device stays signed in.
    /// A refused change is taken back, so that nothing later in the request saves it after all.
    /// </summary>
    private async Task<IReadOnlyList<AccountProblem>> SaveAsync(AppUser user)
    {
        var result = await users.UpdateAsync(user);
        if (!result.Succeeded)
        {
            await database.Entry(user).ReloadAsync();
        }

        return [.. result.Errors.Select(ToProblem).Distinct()];
    }

    private static AccountProblem ToProblem(IdentityError error) => error.Code switch
    {
        nameof(IdentityErrorDescriber.InvalidEmail) => AccountProblem.EmailInvalid,
        nameof(IdentityErrorDescriber.DuplicateEmail) => AccountProblem.EmailTaken,
        nameof(IdentityErrorDescriber.InvalidUserName) => AccountProblem.UserNameInvalid,
        nameof(IdentityErrorDescriber.DuplicateUserName) => AccountProblem.UserNameTaken,
        nameof(IdentityErrorDescriber.PasswordTooShort) => AccountProblem.PasswordTooShort,
        nameof(IdentityErrorDescriber.PasswordMismatch) => AccountProblem.CurrentPasswordWrong,
        _ => throw new InvalidOperationException($"Identity refused the account with the unexpected code '{error.Code}'."),
    };
}
