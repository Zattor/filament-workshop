using FilamentWorkshop.Core.Accounts;
using FilamentWorkshop.Core.Operation;

namespace FilamentWorkshop.Web;

/// <summary>
/// Commands the operator runs in the container, as subcommands of the application itself
/// (for example <c>FilamentWorkshop.Web backup</c>). They read the same settings as the running instance
/// and work on its data while it runs. Commands and their output are English.
/// </summary>
public static class OperatorCommands
{
    private const string Usage = """
        Usage: FilamentWorkshop.Web <command> [--Setting=value ...]
        Commands:
          backup                           Back the database up now.
          reset-operator-password          Print a reset link with which the operator sets a new password.
          transfer-operator <user name>    Make the user with this user name the operator.
          health-check                     Ask the running instance whether it is healthy (for the container's healthcheck).
        Without a command, the application starts the instance.
        """;

    /// <summary>Whether the arguments name a command rather than only settings such as <c>--DataDirectory=…</c>.</summary>
    public static bool IsCommand(string[] args) => args is [var first, ..] && !first.StartsWith('-');

    /// <returns>The exit code: 0 on success, 1 if the command failed, 2 if there is no such command.</returns>
    public static async Task<int> RunAsync(string[] args)
    {
        // Settings start with a dash; everything else after the command is its own argument.
        string[] command = [args[0], .. args[1..].Where(arg => !arg.StartsWith('-'))];
        var configuration = new ConfigurationBuilder()
            .AddEnvironmentVariables()
            .AddCommandLine([.. args[1..].Where(arg => arg.StartsWith('-'))])
            .Build();
        // The instance's content root is the working directory, so relative settings point to the same place.
        var dataDirectory = InstanceConfiguration.DataDirectory(configuration, Directory.GetCurrentDirectory());

        switch (command)
        {
            case ["backup"]:
                return await WithInstanceAsync(configuration, dataDirectory, services => BackUp(services, dataDirectory));
            case ["reset-operator-password"]:
                return await WithAccountsAsync(configuration, dataDirectory, ResetOperatorPasswordAsync);
            case ["health-check"]:
                return await CheckHealthAsync(configuration);
            case ["transfer-operator", var userName]:
                return await WithAccountsAsync(configuration, dataDirectory, (accounts, _) => TransferOperatorAsync(accounts, userName));
            default:
                Console.Error.WriteLine(Usage);
                return 2;
        }
    }

    private static Task<int> BackUp(IServiceProvider services, string dataDirectory)
    {
        var database = services.GetRequiredService<IInstanceDatabase>();
        if (!database.Exists)
        {
            Console.Error.WriteLine($"There is no database in {dataDirectory} to back up.");
            return Task.FromResult(1);
        }

        Console.WriteLine($"Backed up the database to {database.BackUpNow()}.");
        return Task.FromResult(0);
    }

    /// <summary>
    /// Asks the instance in the same container for its state. The runtime image has neither a shell nor curl,
    /// so the healthcheck of the container runs this command instead.
    /// </summary>
    private static async Task<int> CheckHealthAsync(IConfiguration configuration)
    {
        var port = configuration["ASPNETCORE_HTTP_PORTS"]?.Split([';', ','], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "8080";
        var url = configuration["HealthCheckUrl"] ?? $"http://localhost:{port}/health";
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        try
        {
            using var response = await client.GetAsync(url);
            Console.WriteLine($"{url} answered {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
            return response.IsSuccessStatusCode ? 0 : 1;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            Console.Error.WriteLine($"{url} did not answer: {exception.Message}");
            return 1;
        }
    }

    private static async Task<int> ResetOperatorPasswordAsync(AccountService accounts, PublicAddress address)
    {
        if (await accounts.IssueOperatorPasswordResetAsync() is not { } reset)
        {
            Console.Error.WriteLine("There is no operator yet. Redeem the invitation the instance wrote to its log when it first started.");
            return 1;
        }

        Console.WriteLine($"Open this link within {PasswordReset.Validity.TotalHours:0} hours to set a new password for {reset.UserName}; it works once, and any earlier reset link for this account no longer works:");
        Console.WriteLine(address.PasswordResetLink(reset.Token));
        return 0;
    }

    private static async Task<int> TransferOperatorAsync(AccountService accounts, string userName)
    {
        var transfer = await accounts.TransferOperatorAsync(userName);
        switch (transfer.Result)
        {
            case OperatorTransferResult.Transferred:
                Console.WriteLine($"{transfer.UserName} is now the operator; the previous operator is an ordinary user.");
                return 0;
            case OperatorTransferResult.AlreadyOperator:
                Console.WriteLine($"{transfer.UserName} is the operator already.");
                return 0;
            default:
                Console.Error.WriteLine($"There is no account with the user name '{transfer.UserName}'.");
                return 1;
        }
    }

    /// <summary>Runs work on the accounts of the instance, with the services the running instance has for them.</summary>
    private static Task<int> WithAccountsAsync(IConfiguration configuration, string dataDirectory, Func<AccountService, PublicAddress, Task<int>> work) =>
        WithInstanceAsync(configuration, dataDirectory, services =>
        {
            if (!services.GetRequiredService<IInstanceDatabase>().Exists)
            {
                Console.Error.WriteLine($"There is no database in {dataDirectory}. Start the instance first.");
                return Task.FromResult(1);
            }

            return work(services.GetRequiredService<AccountService>(), services.GetRequiredService<PublicAddress>());
        });

    /// <summary>Runs work with the services of the instance, registered as the running instance registers them.</summary>
    private static async Task<int> WithInstanceAsync(IConfiguration configuration, string dataDirectory, Func<IServiceProvider, Task<int>> work)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInstance(configuration, dataDirectory);

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }
}
