using System.Security.Cryptography;
using System.Text;

namespace FilamentWorkshop.Core.Accounts;

public sealed class AccountService(
    IInvitationRepository invitations,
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
        var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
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

            if (account.UserName.Length is 0 or > AccountRules.MaximumUserNameLength)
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

    /// <summary>All accounts of the instance by user name, for the operator's eyes.</summary>
    public async Task<IReadOnlyList<AccountListing>> ListAccountsAsync() =>
        [.. (await accounts.ListAsync()).OrderBy(account => account.UserName, StringComparer.CurrentCultureIgnoreCase)];

    private InvitationState StateOf(Invitation? invitation) =>
        invitation?.StateAt(clock.UtcNow) ?? InvitationState.Unknown;

    private static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
