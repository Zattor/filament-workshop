using System.Security.Cryptography;
using System.Text;

namespace FilamentWorkshop.Core.Accounts;

public sealed class AccountService(
    IInvitationRepository invitations,
    IPasswordResetRepository passwordResets,
    IAccounts accounts,
    IUnitOfWork unitOfWork,
    InstanceClock clock)
{
    /// <summary>
    /// The first start: while no account exists, issues the one invitation that makes its redeemer
    /// the operator and withdraws any issued by earlier starts.
    /// </summary>
    /// <returns>The token of the invitation, or null if an account exists.</returns>
    public Task<string?> IssueFirstInvitationAsync() => unitOfWork.InTransactionAsync(async () =>
    {
        if (await accounts.AnyExistAsync())
        {
            return null;
        }

        await invitations.RemoveAllAsync();
        return await IssueInvitationAsync();
    });

    /// <returns>The token of the invitation. It cannot be recovered later.</returns>
    public async Task<string> IssueInvitationAsync()
    {
        var token = NewToken();
        await invitations.AddAsync(new Invitation
        {
            TokenHash = Hash(token),
            ExpiresAt = clock.UtcNow + Invitation.Validity,
        });
        return token;
    }

    /// <summary>The invitations that can still be redeemed, the one expiring first on top.</summary>
    public async Task<IReadOnlyList<OpenInvitation>> OpenInvitationsAsync() =>
    [
        .. (await invitations.ListUnredeemedAsync())
            .Where(invitation => StateOf(invitation) == InvitationState.Valid)
            .Select(invitation => new OpenInvitation(invitation.Id, invitation.ExpiresAt)),
    ];

    /// <summary>
    /// Revokes an open invitation: from then on it is as if it had never been issued.
    /// </summary>
    /// <returns>False if the invitation was no longer open, so there was nothing to revoke.</returns>
    public Task<bool> RevokeInvitationAsync(Guid invitationId) => unitOfWork.InTransactionAsync(async () =>
    {
        var invitation = await invitations.FindAsync(invitationId);
        if (StateOf(invitation) != InvitationState.Valid)
        {
            return false;
        }

        await invitations.RemoveAsync(invitation!);
        return true;
    });

    public async Task<InvitationState> CheckInvitationAsync(string token) => StateOf(await invitations.FindByTokenHashAsync(Hash(token)));

    /// <summary>
    /// Creates the account and signs it in on the current device. Whoever redeems an invitation
    /// while no account exists becomes the operator.
    /// </summary>
    public async Task<RedeemResult> RedeemInvitationAsync(string token, NewAccount account)
    {
        account = account with { Email = account.Email.Trim(), UserName = account.UserName.Trim() };

        var result = await unitOfWork.InTransactionAsync(async () =>
        {
            var invitation = await invitations.FindByTokenHashAsync(Hash(token));
            var state = StateOf(invitation);
            if (state != InvitationState.Valid)
            {
                return new RedeemResult(state, []);
            }

            if (!IsAllowedUserName(account.UserName))
            {
                return new RedeemResult(state, [AccountProblem.UserNameInvalid]);
            }

            var problems = await accounts.CreateAsync(account, asOperator: !await accounts.AnyExistAsync());
            if (problems.Count == 0)
            {
                await invitations.MarkRedeemedAsync(invitation!, clock.UtcNow);
            }

            return new RedeemResult(state, problems);
        });

        if (result.Succeeded)
        {
            await accounts.SignInAsync(account.Email, account.Password);
        }

        return result;
    }

    public Task<SignInResult> SignInAsync(string email, string password) => accounts.SignInAsync(email.Trim(), password);

    public Task SignOutAsync() => accounts.SignOutAsync();

    public Task<bool> IsOperatorAsync(Guid accountId) => accounts.IsOperatorAsync(accountId);

    /// <summary>Who runs the instance, as everyone in the circle and everyone invited may know.</summary>
    /// <returns>The user name of the operator, or null while no account exists.</returns>
    public Task<string?> FindOperatorUserNameAsync() => accounts.FindOperatorUserNameAsync();

    public Task<OwnAccount> GetOwnAccountAsync(Guid accountId) => accounts.GetAsync(accountId);

    /// <returns>The problems that kept the user name as it was; none if it is changed.</returns>
    public async Task<IReadOnlyList<AccountProblem>> ChangeUserNameAsync(Guid accountId, string userName)
    {
        userName = userName.Trim();
        return IsAllowedUserName(userName)
            ? await accounts.ChangeUserNameAsync(accountId, userName)
            : [AccountProblem.UserNameInvalid];
    }

    /// <summary>Changes the e-mail address the user signs in with; it takes the current password.</summary>
    /// <returns>The problems that kept the e-mail address as it was; none if it is changed.</returns>
    public Task<IReadOnlyList<AccountProblem>> ChangeEmailAsync(Guid accountId, string currentPassword, string email) =>
        accounts.ChangeEmailAsync(accountId, currentPassword, email.Trim());

    /// <summary>
    /// Changes the password; it takes the current one. Every other device of the account is signed
    /// out by this, the one making the request stays signed in.
    /// </summary>
    /// <returns>The problems that kept the password as it was; none if it is changed.</returns>
    public Task<IReadOnlyList<AccountProblem>> ChangePasswordAsync(Guid accountId, string currentPassword, string newPassword) =>
        accounts.ChangePasswordAsync(accountId, currentPassword, newPassword);

    /// <summary>All accounts of the instance by user name, for the operator's eyes.</summary>
    public async Task<IReadOnlyList<AccountListing>> ListAccountsAsync() =>
        [.. (await accounts.ListAsync()).OrderBy(account => account.UserName, StringComparer.CurrentCultureIgnoreCase)];

    /// <summary>
    /// Creates a reset link for the account; any earlier one of the account that was not used stops working.
    /// </summary>
    /// <returns>Null if the account does not exist (any more).</returns>
    public Task<IssuedPasswordReset?> IssuePasswordResetAsync(Guid accountId) => unitOfWork.InTransactionAsync(async () =>
        await accounts.FindAsync(accountId) is { } account ? await IssuePasswordResetAsync(account) : null);

    /// <summary>The operator's way back in when they no longer know their password: a reset link for themself.</summary>
    /// <returns>Null while there is no operator yet.</returns>
    public Task<IssuedPasswordReset?> IssueOperatorPasswordResetAsync() => unitOfWork.InTransactionAsync(async () =>
        await accounts.FindOperatorAsync() is { } account ? await IssuePasswordResetAsync(account) : null);

    public async Task<PasswordResetState> CheckPasswordResetAsync(string token) =>
        StateOf(await passwordResets.FindByTokenHashAsync(Hash(token)));

    /// <summary>
    /// Sets the new password of the account the reset link is for. Every session of the account ends;
    /// nobody is signed in by this.
    /// </summary>
    public Task<PasswordResetResult> ResetPasswordAsync(string token, string newPassword) => unitOfWork.InTransactionAsync(async () =>
    {
        var reset = await passwordResets.FindByTokenHashAsync(Hash(token));
        var state = StateOf(reset);
        if (state != PasswordResetState.Valid)
        {
            return new PasswordResetResult(state, []);
        }

        var problems = await accounts.ResetPasswordAsync(reset!.AccountId, newPassword);
        if (problems.Count == 0)
        {
            await passwordResets.MarkUsedAsync(reset, clock.UtcNow);
        }

        return new PasswordResetResult(state, problems);
    });

    /// <summary>Hands the operator role to the account with this user name; there stays exactly one operator.</summary>
    public Task<OperatorTransfer> TransferOperatorAsync(string userName) => unitOfWork.InTransactionAsync(async () =>
    {
        userName = userName.Trim();
        var account = await accounts.FindByUserNameAsync(userName);
        if (account is null)
        {
            return new OperatorTransfer(OperatorTransferResult.UnknownUser, userName);
        }

        if (account.IsOperator)
        {
            return new OperatorTransfer(OperatorTransferResult.AlreadyOperator, account.UserName);
        }

        await accounts.TransferOperatorAsync(account.Id);
        return new OperatorTransfer(OperatorTransferResult.Transferred, account.UserName);
    });

    private async Task<IssuedPasswordReset> IssuePasswordResetAsync(AccountListing account)
    {
        var token = NewToken();
        await passwordResets.ReplaceAsync(new PasswordReset
        {
            AccountId = account.Id,
            TokenHash = Hash(token),
            ExpiresAt = clock.UtcNow + PasswordReset.Validity,
        });
        return new IssuedPasswordReset(account.UserName, token);
    }

    private static bool IsAllowedUserName(string userName) => userName.Length is > 0 and <= AccountRules.MaximumUserNameLength;

    private InvitationState StateOf(Invitation? invitation) =>
        invitation?.StateAt(clock.UtcNow) ?? InvitationState.Unknown;

    private PasswordResetState StateOf(PasswordReset? reset) =>
        reset?.StateAt(clock.UtcNow) ?? PasswordResetState.Unknown;

    private static string NewToken() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    private static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
