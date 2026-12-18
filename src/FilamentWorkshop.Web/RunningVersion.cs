using System.Reflection;

namespace FilamentWorkshop.Web;

/// <summary>
/// The version the build stamped on the application, from the tag of the release (see the Dockerfile).
/// The instance only shows it; it never looks for newer versions.
/// </summary>
public static class RunningVersion
{
    /// <summary>The version without the commit it was built from, for example <c>1.2.0</c>.</summary>
    public static string Value { get; } =
        typeof(RunningVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
}
