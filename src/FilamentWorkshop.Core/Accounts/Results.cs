namespace FilamentWorkshop.Core.Accounts;

/// <summary>What the invited person chose when redeeming an invitation.</summary>
public sealed record NewAccount(string Email, string UserName, string Password);

/// <summary>Why an account could not be created as asked.</summary>
public enum AccountProblem
{
    EmailInvalid,
    EmailTaken,
    UserNameInvalid,
    UserNameTaken,
    PasswordTooShort,
}

/// <summary>
/// The outcome of redeeming an invitation: the account exists and is signed in only if the
/// invitation was valid and there were no problems with the account.
/// </summary>
public sealed record RedeemResult(InvitationState InvitationState, IReadOnlyList<AccountProblem> Problems)
{
    public bool Succeeded => InvitationState == InvitationState.Valid && Problems.Count == 0;
}

public enum SignInResult
{
    SignedIn,

    /// <summary>Unknown e-mail address or wrong password; which of the two is not told.</summary>
    WrongCredentials,

    /// <summary>Too many failed attempts; the account accepts no sign-in for a while.</summary>
    LockedOut,
}
