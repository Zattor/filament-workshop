namespace FilamentWorkshop.Core.Accounts;

/// <summary>The outcome of handing over the operator role, with the user name as the account has it, or as given if there is no such account.</summary>
public sealed record OperatorTransfer(OperatorTransferResult Result, string UserName);

public enum OperatorTransferResult
{
    Transferred,
    AlreadyOperator,

    /// <summary>No account has the given user name.</summary>
    UnknownUser,
}
