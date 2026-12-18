using FilamentWorkshop.Infrastructure;

namespace FilamentWorkshop.Web;

/// <summary>
/// Commands the operator runs in the container, as subcommands of the application itself
/// (for example <c>FilamentWorkshop.Web backup</c>). They read the same settings as the running instance.
/// Commands and their output are English.
/// </summary>
public static class OperatorCommands
{
    /// <summary>Whether the arguments name a command rather than only settings such as <c>--DataDirectory=…</c>.</summary>
    public static bool IsCommand(string[] args) => args is [var first, ..] && !first.StartsWith('-');

    /// <returns>The exit code: 0 on success.</returns>
    public static int Run(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .AddEnvironmentVariables()
            .AddCommandLine(args[1..])
            .Build();
        // The instance's content root is the working directory, so relative settings point to the same place.
        var dataDirectory = InstanceConfiguration.DataDirectory(configuration, Directory.GetCurrentDirectory());

        switch (args[0])
        {
            case "backup":
                return BackUp(configuration, dataDirectory);
            default:
                Console.Error.WriteLine($"Unknown command '{args[0]}'. Commands: backup (back the database up now).");
                return 2;
        }
    }

    private static int BackUp(IConfiguration configuration, string dataDirectory)
    {
        var path = InfrastructureRegistration.BackUpNow(dataDirectory, InstanceConfiguration.Backups(configuration, dataDirectory), TimeProvider.System);
        if (path is null)
        {
            Console.Error.WriteLine($"There is no database in {dataDirectory} to back up.");
            return 1;
        }

        Console.WriteLine($"Backed up the database to {path}.");
        return 0;
    }
}
