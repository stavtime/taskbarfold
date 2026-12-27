namespace TaskbarFold.Core.Services;

/// <summary>Only group shortcuts use the native sender. Settings and startup always use the resident.</summary>
public static class GroupLinkTarget
{
    public const string ResidentName = "TaskbarFold.exe";
    public const string LauncherName = "TaskbarFold.Launcher.exe";

    public static string LauncherBeside(string executable) =>
        Path.Combine(Path.GetDirectoryName(executable) ?? string.Empty, LauncherName);

    public static string Choose(string executable)
    {
        var launcher = LauncherBeside(executable);
        return string.Equals(Path.GetFileName(executable), ResidentName, StringComparison.OrdinalIgnoreCase)
            && File.Exists(launcher) ? launcher : executable;
    }
}
