using FilamentWorkshop.Core.Requests;

namespace FilamentWorkshop.Core.Accounts;

/// <summary>
/// Deleting an account, by the user themself or by the operator. It takes effect at once and leaves no grace period:
/// the user leaves the circle with their inventory, their sessions end and their requests are settled.
/// </summary>
public sealed class AccountDeletionService(IAccounts accounts, RequestService requests, IUnitOfWork unitOfWork)
{
    /// <summary>
    /// Deletes the account. Running requests from and to the user lapse, unread for the other side; closed ones stay
    /// with the other side without anything of the user's. The operator's account is refused while it is the operator's.
    /// </summary>
    public async Task<AccountDeletion> DeleteAsync(Guid accountId)
    {
        var (outcome, events) = await unitOfWork.InTransactionAsync(async () =>
        {
            if (await accounts.FindAsync(accountId) is not { } account)
            {
                return (AccountDeletion.NotFound, NoEvents);
            }

            if (account.IsOperator)
            {
                return (AccountDeletion.IsOperator, NoEvents);
            }

            var lapsed = await requests.ForgetAccountAsync(accountId);

            // The inventory, the sharing, reset links and every session go with the account itself.
            // Push subscriptions (#38) are to go with it too: a table of them is to delete its rows along with the account.
            await accounts.DeleteAsync(accountId);
            return (AccountDeletion.Deleted, lapsed);
        });
        await requests.DeliverAsync(events);
        return outcome;
    }

    private static readonly IReadOnlyList<RequestEvent> NoEvents = [];
}
