using FilamentWorkshop.Core.Accounts;

namespace FilamentWorkshop.Web;

/// <summary>
/// The commands the operator runs in the container, as subcommands of the application itself,
/// for example <c>dotnet FilamentWorkshop.Web.dll reset-operator-password</c>. Commands and their
/// output are English, like the log.
/// </summary>
internal sealed class OperatorCommands
{
    private const string Usage = """
        Usage:
          reset-operator-password          Print a reset link with which the operator sets a new password.
          transfer-operator <user name>    Make the user with this user name the operator.
        Without a command, the application starts the instance.
        """;

    private readonly string[] _arguments;

    private OperatorCommands(string[] arguments) => _arguments = arguments;

    /// <summary>Null if the arguments ask for no command, so the instance is to start.</summary>
    public static OperatorCommands? From(string[] arguments) =>
        arguments is [var first, ..] && !first.StartsWith('-') ? new OperatorCommands(arguments) : null;

    /// <summary>True if the arguments name a known command in the right form.</summary>
    public bool IsValid(TextWriter output)
    {
        if (_arguments is ["reset-operator-password"] or ["transfer-operator", _])
        {
            return true;
        }

        output.WriteLine(Usage);
        return false;
    }

    /// <returns>The exit code of the process.</returns>
    public async Task<int> RunAsync(IServiceProvider services, TextWriter output)
    {
        await using var scope = services.CreateAsyncScope();
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();
        var address = services.GetRequiredService<PublicAddress>();

        switch (_arguments)
        {
            case ["reset-operator-password"]:
                if (await accounts.IssueOperatorPasswordResetAsync() is not { } reset)
                {
                    output.WriteLine("There is no operator yet. Redeem the invitation the instance wrote to its log when it first started.");
                    return 1;
                }

                output.WriteLine($"Open this link within {PasswordReset.Validity.TotalHours:0} hours to set a new password for {reset.UserName}; it works once, and any earlier reset link for this account no longer works:");
                output.WriteLine(address.PasswordResetLink(reset.Token));
                return 0;

            case ["transfer-operator", var userName]:
                var transfer = await accounts.TransferOperatorAsync(userName);
                switch (transfer.Result)
                {
                    case OperatorTransferResult.Transferred:
                        output.WriteLine($"{transfer.UserName} is now the operator; the previous operator is an ordinary user.");
                        return 0;
                    case OperatorTransferResult.AlreadyOperator:
                        output.WriteLine($"{transfer.UserName} is the operator already.");
                        return 0;
                    default:
                        output.WriteLine($"There is no account with the user name '{transfer.UserName}'.");
                        return 1;
                }

            default:
                throw new InvalidOperationException("Run only commands that are valid.");
        }
    }
}
