using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using TaskbarFold.Core.Models;
using TaskbarFold.Core.Services;

namespace TaskbarFold.Core.Interop;

/// <param name="TargetPath">Executable the link points at.</param>
/// <param name="Arguments">Command line passed to the target.</param>
/// <param name="WorkingDirectory">Start-in folder.</param>
/// <param name="Description">Tooltip text.</param>
/// <param name="IconPath">Path of the .ico supplying the tile.</param>
/// <param name="AppUserModelId">
/// Written to <c>System.AppUserModel.ID</c>. Without a distinct value per group
/// Windows merges every pinned group into one taskbar button.
/// </param>
public sealed record ShellLinkData(
    string TargetPath,
    string? Arguments = null,
    string? WorkingDirectory = null,
    string? Description = null,
    string? IconPath = null,
    string? AppUserModelId = null);

public interface IShellLinkWriter
{
    void CreateOrUpdate(string linkPath, ShellLinkData data);
}

/// <summary>
/// Creates and edits .lnk files.
///
/// Edits load the existing file and save it back in place. Deleting and recreating the
/// .lnk would be simpler but it drops the taskbar pin, because Windows tracks the pin
/// by the file's identity rather than its path.
/// </summary>
public sealed class ShellLink : IShellLinkWriter
{
    /// <summary>Size of a PROPVARIANT on 64-bit Windows, with headroom.</summary>
    private const int PropVariantSize = 32;

    /// <summary>STGM_READ — enough to read a link back.</summary>
    private const int StgmRead = 0x00000000;

    /// <summary>
    /// STGM_READWRITE. Loading an existing link read-only yields a read-only property
    /// store, and writing the AppUserModelID then fails with STG_E_ACCESSDENIED.
    /// </summary>
    private const int StgmReadWrite = 0x00000002;

    private const uint SlgpRawPath = 0x00000004;

    public static ShellLink Instance { get; } = new();

    public void CreateOrUpdate(string linkPath, ShellLinkData data)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(linkPath);
        ArgumentNullException.ThrowIfNull(data);

        var directory = Path.GetDirectoryName(linkPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        object? comObject = null;
        try
        {
            comObject = new ShellLinkCoClass();
            var link = (IShellLinkW)comObject;
            var persist = (IPersistFile)comObject;

            if (File.Exists(linkPath))
            {
                // Load first so unrelated properties written by the shell survive the edit.
                persist.Load(linkPath, StgmReadWrite);
            }

            link.SetPath(data.TargetPath);
            link.SetArguments(data.Arguments ?? string.Empty);
            link.SetWorkingDirectory(
                data.WorkingDirectory ?? Path.GetDirectoryName(data.TargetPath) ?? string.Empty);
            link.SetDescription(Truncate(data.Description ?? string.Empty, 259));

            if (!string.IsNullOrWhiteSpace(data.IconPath))
            {
                link.SetIconLocation(data.IconPath, 0);
            }

            if (!string.IsNullOrWhiteSpace(data.AppUserModelId))
            {
                SetAppUserModelId(comObject, data.AppUserModelId);
            }

            persist.Save(linkPath, true);
        }
        finally
        {
            if (comObject is not null)
            {
                Marshal.ReleaseComObject(comObject);
            }
        }
    }

    /// <summary>Reads back the AUMID of an existing link, or null when it carries none.</summary>
    public string? ReadAppUserModelId(string linkPath)
    {
        if (!File.Exists(linkPath))
        {
            return null;
        }

        object? comObject = null;
        try
        {
            comObject = new ShellLinkCoClass();
            ((IPersistFile)comObject).Load(linkPath, StgmRead);
            return GetAppUserModelId(comObject);
        }
        catch (Exception ex) when (ex is COMException or IOException)
        {
            return null;
        }
        finally
        {
            if (comObject is not null)
            {
                Marshal.ReleaseComObject(comObject);
            }
        }
    }

    /// <summary>Reads the icon path a shortcut points at, or null when it has none.</summary>
    public string? ReadIconLocation(string linkPath)
    {
        if (!File.Exists(linkPath))
        {
            return null;
        }

        object? comObject = null;
        try
        {
            comObject = new ShellLinkCoClass();
            ((IPersistFile)comObject).Load(linkPath, StgmRead);

            var buffer = new StringBuilder(1024);
            ((IShellLinkW)comObject).GetIconLocation(buffer, buffer.Capacity, out _);

            var value = buffer.ToString();
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }
        catch (Exception ex) when (ex is COMException or IOException)
        {
            return null;
        }
        finally
        {
            if (comObject is not null)
            {
                Marshal.ReleaseComObject(comObject);
            }
        }
    }

    /// <summary>
    /// Changes only the icon of an existing shortcut, leaving everything else — including
    /// the AppUserModelID that keeps the taskbar pin distinct — exactly as it was.
    /// </summary>
    public void SetIconLocation(string linkPath, string iconPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(linkPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(iconPath);

        object? comObject = null;
        try
        {
            comObject = new ShellLinkCoClass();
            var persist = (IPersistFile)comObject;

            persist.Load(linkPath, StgmReadWrite);
            ((IShellLinkW)comObject).SetIconLocation(iconPath, 0);
            persist.Save(linkPath, true);
        }
        finally
        {
            if (comObject is not null)
            {
                Marshal.ReleaseComObject(comObject);
            }
        }
    }

    /// <summary>Retargets a TaskbarFold group shortcut in place, retaining its pin identity.</summary>
    public bool RetargetGroup(string linkPath, string targetPath, string? localExecutable = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(linkPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetPath);

        var workingDirectory = Path.GetDirectoryName(targetPath) ?? string.Empty;
        object? comObject = null;
        try
        {
            comObject = new ShellLinkCoClass();
            var persist = (IPersistFile)comObject;
            persist.Load(linkPath, StgmRead);
            if (!NeedsGroupRetargeting(comObject, targetPath, workingDirectory, localExecutable))
            {
                return false;
            }

            persist.Load(linkPath, StgmReadWrite);
            if (!NeedsGroupRetargeting(comObject, targetPath, workingDirectory, localExecutable))
            {
                return false;
            }

            var link = (IShellLinkW)comObject;
            link.SetPath(targetPath);
            link.SetWorkingDirectory(workingDirectory);
            persist.Save(linkPath, true);
            return true;
        }
        finally
        {
            if (comObject is not null)
            {
                Marshal.ReleaseComObject(comObject);
            }
        }
    }

    private static bool NeedsGroupRetargeting(object comObject, string targetPath, string workingDirectory,
        string? localExecutable)
    {
        var appId = GetAppUserModelId(comObject);
        var prefix = GroupIdentity.AppUserModelIdPrefix;
        if (appId is null || !appId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
            !Guid.TryParseExact(appId.AsSpan(prefix.Length), "N", out var groupId))
        {
            return false;
        }

        var link = (IShellLinkW)comObject;
        var buffer = new StringBuilder(1024);
        link.GetArguments(buffer, buffer.Capacity);
        var arguments = buffer.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (arguments.Length != 2 || !string.Equals(arguments[0], "--group", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var groupArgument = arguments[1].AsSpan();
        if (groupArgument.Length >= 2 && groupArgument[0] == '"' && groupArgument[^1] == '"')
        {
            groupArgument = groupArgument[1..^1];
        }

        if (!Guid.TryParse(groupArgument, out var argumentId) || argumentId != groupId)
        {
            return false;
        }

        buffer.Clear();
        link.GetPath(buffer, buffer.Capacity, nint.Zero, SlgpRawPath);
        var current = buffer.ToString();
        // Automatic repair must not claim pins belonging to another portable copy.
        // Only an explicit Setup migration may move a pin between installations.
        if (localExecutable is not null &&
            !string.Equals(current, localExecutable, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(current, GroupLinkTarget.LauncherBeside(localExecutable), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.Equals(current, targetPath, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        buffer.Clear();
        link.GetWorkingDirectory(buffer, buffer.Capacity);
        return !string.Equals(buffer.ToString(), workingDirectory, StringComparison.OrdinalIgnoreCase);
    }

    private static string? GetAppUserModelId(object comObject)
    {
        var store = (IPropertyStore)comObject;
        var buffer = Marshal.AllocCoTaskMem(PropVariantSize);
        try
        {
            InitializeZeroed(buffer);
            var key = ShellGuids.PKEY_AppUserModel_ID;
            store.GetValue(in key, buffer);
            if (Marshal.ReadInt16(buffer) != NativeMethods.VT_LPWSTR)
            {
                return null;
            }

            var stringPointer = Marshal.ReadIntPtr(buffer, NativeMethods.PropVariantValueOffset);
            return stringPointer == nint.Zero ? null : Marshal.PtrToStringUni(stringPointer);
        }
        finally
        {
            NativeMethods.PropVariantClear(buffer);
            Marshal.FreeCoTaskMem(buffer);
        }
    }

    /// <summary>Builds a VT_LPWSTR PROPVARIANT whose string is freed by PropVariantClear.</summary>
    private static void SetAppUserModelId(object comObject, string appUserModelId)
    {
        var store = (IPropertyStore)comObject;
        var buffer = Marshal.AllocCoTaskMem(PropVariantSize);
        try
        {
            InitializeZeroed(buffer);

            var value = Marshal.StringToCoTaskMemUni(appUserModelId);
            Marshal.WriteInt16(buffer, 0, NativeMethods.VT_LPWSTR);
            Marshal.WriteIntPtr(buffer, NativeMethods.PropVariantValueOffset, value);

            var key = ShellGuids.PKEY_AppUserModel_ID;
            store.SetValue(in key, buffer);
            store.Commit();
        }
        finally
        {
            NativeMethods.PropVariantClear(buffer);
            Marshal.FreeCoTaskMem(buffer);
        }
    }

    private static void InitializeZeroed(nint buffer)
    {
        for (var i = 0; i < PropVariantSize; i++)
        {
            Marshal.WriteByte(buffer, i, 0);
        }
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
