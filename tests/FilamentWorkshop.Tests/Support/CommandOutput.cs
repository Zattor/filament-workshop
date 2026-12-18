using System.Text;

namespace FilamentWorkshop.Tests.Support;

/// <summary>
/// Catches what a command prints to the console while tests run side by side: each command run
/// writes to the writer of its own flow of execution, everything else goes to the console as before.
/// </summary>
internal static class CommandOutput
{
    private static readonly Lock Gate = new();
    private static bool _installed;

    /// <summary>Where the console writes in the current flow of execution; null for the real console.</summary>
    public static AsyncLocal<TextWriter?> Current { get; } = new();

    public static void Install()
    {
        lock (Gate)
        {
            if (_installed)
            {
                return;
            }

            Console.SetOut(new Router(Console.Out));
            Console.SetError(new Router(Console.Error));
            _installed = true;
        }
    }

    /// <summary>A command's own output; a test reads standard output and errors together.</summary>
    private sealed class Router(TextWriter console) : TextWriter
    {
        public override Encoding Encoding => console.Encoding;

        private TextWriter Target => Current.Value ?? console;

        public override void Write(char value)
        {
            var target = Target;
            lock (target)
            {
                target.Write(value);
            }
        }

        public override void Write(string? value)
        {
            var target = Target;
            lock (target)
            {
                target.Write(value);
            }
        }

        public override void WriteLine(string? value)
        {
            var target = Target;
            lock (target)
            {
                target.WriteLine(value);
            }
        }
    }
}

/// <summary>What a command printed, standard output and errors together, and how it ended.</summary>
public sealed record CommandResult(int ExitCode, string Output);
