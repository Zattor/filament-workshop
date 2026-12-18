namespace FilamentWorkshop.Core.Accounts;

/// <summary>What the invited person chose when redeeming an invitation.</summary>
public sealed record NewAccount(string Email, string UserName, string Password);

/// <summary>An invitation that can still be redeemed, as the operator sees it; its link cannot be shown again.</summary>
public sealed record OpenInvitation(Guid Id, DateTimeOffset ExpiresAt);

/// <summary>An account as the operator sees it in the list of accounts; nobody else is shown the e-mail address.</summary>
public sealed record AccountListing(Guid Id, string UserName, string Email, bool IsOperator);

/// <summary>The account as the user themself sees it.</summary>
public sealed record OwnAccount(string UserName, string Email, bool IsOperator);

/// <summary>Why an account could not be created or changed as asked.</summary>
public enum AccountProblem
{
    /// <summary>The change needs the current password, and what was given is not it.</summary>
    CurrentPasswordWrong,

    /// <summary>Too many wrong passwords; the account accepts none for a while, at sign-in neither.</summary>
    TooManyAttempts,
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

/// <summary>The outcome of deleting an account.</summary>
public enum AccountDeletion
{
    Deleted,

    /// <summary>There is no such account (any more).</summary>
    NotFound,

    /// <summary>The operator cannot delete their own account while they are operator; the role is handed on by a command first.</summary>
    IsOperator,
}
