using FilamentWorkshop.Core.Accounts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SignInResult = FilamentWorkshop.Core.Accounts.SignInResult;

namespace FilamentWorkshop.Infrastructure.Accounts;

internal sealed class IdentityAccounts(UserManager<AppUser> users, SignInManager<AppUser> signIn) : IAccounts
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

    public async Task<IReadOnlyList<AccountListing>> ListAsync() => await users.Users
        .Select(user => new AccountListing(user.Id, user.UserName!, user.Email!, user.IsOperator))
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

    private static AccountProblem ToProblem(IdentityError error) => error.Code switch
    {
        nameof(IdentityErrorDescriber.InvalidEmail) => AccountProblem.EmailInvalid,
        nameof(IdentityErrorDescriber.DuplicateEmail) => AccountProblem.EmailTaken,
        nameof(IdentityErrorDescriber.InvalidUserName) => AccountProblem.UserNameInvalid,
        nameof(IdentityErrorDescriber.DuplicateUserName) => AccountProblem.UserNameTaken,
        nameof(IdentityErrorDescriber.PasswordTooShort) => AccountProblem.PasswordTooShort,
        _ => throw new InvalidOperationException($"Identity refused the account with the unexpected code '{error.Code}'."),
    };
}
