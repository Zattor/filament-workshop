using FilamentWorkshop.Core.Accounts;
using FilamentWorkshop.Core.Circle;
using FilamentWorkshop.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SignInResult = FilamentWorkshop.Core.Accounts.SignInResult;

namespace FilamentWorkshop.Infrastructure.Accounts;

internal sealed class IdentityAccounts(
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn,
    AppDbContext database,
    ILogger<IdentityAccounts> logger) : IAccounts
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
        var user = await FindUserAsync(accountId);
        return new OwnAccount(user.UserName!, user.Email!, user.IsOperator);
    }

    public async Task<IReadOnlyList<AccountProblem>> ChangeUserNameAsync(Guid accountId, string userName)
    {
        var user = await FindUserAsync(accountId);
        user.UserName = userName;
        return await SaveAsync(user);
    }

    public async Task<IReadOnlyList<AccountProblem>> ChangeEmailAsync(Guid accountId, string currentPassword, string email)
    {
        var user = await FindUserAsync(accountId);
        if (await CheckCurrentPasswordAsync(user, currentPassword) is { } problem)
        {
            return [problem];
        }

        user.Email = email;
        return await SaveAsync(user);
    }

    public async Task<IReadOnlyList<AccountProblem>> ChangePasswordAsync(Guid accountId, string currentPassword, string newPassword)
    {
        var user = await FindUserAsync(accountId);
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

    public async Task<IReadOnlyList<AccountListing>> ListAsync() => await Listings(users.Users).ToListAsync();

    public Task<AccountListing?> FindAsync(Guid accountId) =>
        Listings(users.Users.Where(user => user.Id == accountId)).SingleOrDefaultAsync();

    public Task<AccountListing?> FindByUserNameAsync(string userName)
    {
        var normalized = users.NormalizeName(userName);
        return Listings(users.Users.Where(user => user.NormalizedUserName == normalized)).SingleOrDefaultAsync();
    }

    public Task<AccountListing?> FindOperatorAsync() =>
        Listings(users.Users.Where(user => user.IsOperator)).SingleOrDefaultAsync();

    public async Task<IReadOnlyList<AccountProblem>> ResetPasswordAsync(Guid accountId, string newPassword)
    {
        var user = await FindUserAsync(accountId);
        foreach (var validator in users.PasswordValidators)
        {
            var validation = await validator.ValidateAsync(users, user, newPassword);
            if (!validation.Succeeded)
            {
                return [.. validation.Errors.Select(ToProblem).Distinct()];
            }
        }

        user.PasswordHash = users.PasswordHasher.HashPassword(user, newPassword);
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;

        // A new security stamp, which no session issued before carries; this also saves the account.
        var result = await users.UpdateSecurityStampAsync(user);
        return [.. result.Errors.Select(ToProblem).Distinct()];
    }

    public async Task TransferOperatorAsync(Guid accountId)
    {
        // Two steps: at no moment may there be two operators, as the index on the column demands.
        foreach (var current in await users.Users.Where(user => user.IsOperator).ToListAsync())
        {
            current.IsOperator = false;
            await SaveOrThrowAsync(current);
        }

        var next = await FindUserAsync(accountId);
        next.IsOperator = true;
        await SaveOrThrowAsync(next);
    }

    public async Task DeleteAsync(Guid accountId)
    {
        // The database takes along what belongs to the account alone: its filaments, its sharing and its reset links.
        var result = await users.DeleteAsync(await FindUserAsync(accountId));
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"Identity refused to delete account {accountId}: {string.Join(", ", result.Errors.Select(error => error.Code))}.");
        }

        // The internal id alone: the log keeps no e-mail address, and the user name would outlive the account in it.
        logger.LogInformation("Deleted account {AccountId}.", accountId);
    }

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

    private static IQueryable<AccountListing> Listings(IQueryable<AppUser> accounts) =>
        accounts.Select(user => new AccountListing(user.Id, user.UserName!, user.Email!, user.IsOperator));

    private async Task SaveOrThrowAsync(AppUser user)
    {
        var result = await users.UpdateAsync(user);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"Identity refused to save account {user.Id}: {string.Join(", ", result.Errors.Select(error => error.Code))}.");
        }
    }

    private async Task<AppUser> FindUserAsync(Guid accountId) =>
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
