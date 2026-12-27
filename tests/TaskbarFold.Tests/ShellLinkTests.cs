using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using FluentAssertions;
using TaskbarFold.Core.Interop;
using TaskbarFold.Core.Models;
using TaskbarFold.Core.Services;
using Xunit;

namespace TaskbarFold.Tests;

/// <summary>
/// Exercises the real shell COM objects. These are the pieces that decide whether a
/// pinned group works at all, and they cannot be meaningfully faked.
/// </summary>
public sealed class ShellLinkTests
{
    private static string Notepad => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.System), "notepad.exe");

    [Fact]
    public void CreateOrUpdate_WritesALinkCarryingTheAppUserModelId()
    {
        using var temp = new TestDirectory();
        var linkPath = temp.File("group.lnk");
        var group = new Group { Name = "Work" };

        ShellLink.Instance.CreateOrUpdate(linkPath, new ShellLinkData(
            TargetPath: Notepad,
            Arguments: $"--group {group.Id}",
            Description: "TaskbarFold group: Work",
            AppUserModelId: group.AppUserModelId));

        File.Exists(linkPath).Should().BeTrue();

        // Without a distinct AUMID Windows merges every pinned group into one button,
        // so this property is the whole reason the .lnk is generated rather than copied.
        ShellLink.Instance.ReadAppUserModelId(linkPath).Should().Be(group.AppUserModelId);
    }

    [Fact]
    public void CreateOrUpdate_EditsAnExistingLinkInPlace()
    {
        using var temp = new TestDirectory();
        var linkPath = temp.File("group.lnk");
        var group = new Group { Name = "Work" };

        ShellLink.Instance.CreateOrUpdate(linkPath, new ShellLinkData(
            TargetPath: Notepad,
            Arguments: $"--group {group.Id}",
            AppUserModelId: group.AppUserModelId));

        var createdAt = File.GetCreationTimeUtc(linkPath);

        // Renaming a group must not recreate the file: Windows tracks the taskbar pin by
        // the shortcut's identity, so a delete-and-recreate silently unpins the group.
        group.Name = "Work (renamed)";
        ShellLink.Instance.CreateOrUpdate(linkPath, new ShellLinkData(
            TargetPath: Notepad,
            Arguments: $"--group {group.Id}",
            Description: "TaskbarFold group: Work (renamed)",
            AppUserModelId: group.AppUserModelId));

        File.GetCreationTimeUtc(linkPath).Should().Be(createdAt);
        ShellLink.Instance.ReadAppUserModelId(linkPath).Should().Be(group.AppUserModelId);
    }

    [Fact]
    public void ReadAppUserModelId_ReturnsNullForAMissingFile()
    {
        using var temp = new TestDirectory();

        ShellLink.Instance.ReadAppUserModelId(temp.File("nope.lnk")).Should().BeNull();
    }

    [Fact]
    public void RetargetGroup_UpdatesARenamedPortableTargetAndPreservesThePin()
    {
        using var temp = new TestDirectory();
        var portableDirectory = Directory.CreateDirectory(temp.File("portable")).FullName;
        var portable = Path.Combine(portableDirectory, "Renamed portable.exe");
        var installDirectory = Directory.CreateDirectory(temp.File("installed")).FullName;
        var installed = Path.Combine(installDirectory, "TaskbarFold.exe");
        File.Copy(Notepad, portable);
        File.Copy(Notepad, installed);

        var linkPath = temp.File("group.lnk");
        var group = new Group { Name = "Work" };
        var arguments = $"--group \"{group.Id}\"";
        const string description = "TaskbarFold group: Work";
        ShellLink.Instance.CreateOrUpdate(linkPath, new ShellLinkData(
            TargetPath: portable,
            Arguments: arguments,
            WorkingDirectory: portableDirectory,
            Description: description,
            IconPath: Notepad,
            AppUserModelId: group.AppUserModelId));
        var createdAt = File.GetCreationTimeUtc(linkPath);

        ShellLink.Instance.RetargetGroup(linkPath, installed).Should().BeTrue();

        var launch = ReadLinkLaunch(linkPath);
        launch.Target.Should().BeEquivalentTo(installed);
        launch.WorkingDirectory.Should().BeEquivalentTo(installDirectory);
        launch.Arguments.Should().Be(arguments);
        launch.Description.Should().Be(description);
        File.GetCreationTimeUtc(linkPath).Should().Be(createdAt);
        ShellLink.Instance.ReadAppUserModelId(linkPath).Should().Be(group.AppUserModelId);
        ShellLink.Instance.ReadIconLocation(linkPath).Should().BeEquivalentTo(Notepad);
        ShellLink.Instance.RetargetGroup(linkPath, installed).Should().BeFalse();
    }

    [Fact]
    public void LocalRepair_RoundTripsThroughLauncherWithoutClaimingAnotherCopy()
    {
        using var temp = new TestDirectory();
        var app = temp.File(GroupLinkTarget.ResidentName);
        var launcher = temp.File(GroupLinkTarget.LauncherName);
        var renamed = temp.File("My portable.exe");
        var other = Path.Combine(temp.Path, "other", GroupLinkTarget.ResidentName);
        var pin = temp.File("Tools.lnk");
        File.Copy(Notepad, app);
        GroupLinkTarget.Choose(app).Should().Be(app);
        File.Copy(Notepad, launcher);
        GroupLinkTarget.Choose(renamed).Should().Be(renamed);
        GroupLinkTarget.Choose(app).Should().Be(launcher);

        var group = new Group();
        var link = ShellLink.Instance;
        var args = $"--group {group.Id}";
        link.CreateOrUpdate(pin, new ShellLinkData(app, args, temp.Path, "Tools", Notepad, group.AppUserModelId));
        var original = File.GetCreationTimeUtc(pin);
        link.RetargetGroup(pin, other, other).Should().BeFalse();
        link.RetargetGroup(pin, launcher, app).Should().BeTrue();
        ReadLinkLaunch(pin).Target.Should().BeEquivalentTo(launcher);
        link.RetargetGroup(pin, launcher, app).Should().BeFalse();
        File.Delete(launcher);
        link.RetargetGroup(pin, GroupLinkTarget.Choose(app), app).Should().BeTrue();
        var restored = ReadLinkLaunch(pin);
        restored.Target.Should().BeEquivalentTo(app);
        restored.Description.Should().Be("Tools");
        restored.Arguments.Should().Be(args);
        link.ReadAppUserModelId(pin).Should().Be(group.AppUserModelId);
        link.ReadIconLocation(pin).Should().BeEquivalentTo(Notepad);
        File.GetCreationTimeUtc(pin).Should().Be(original);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetargetGroup_LeavesUnrelatedAndMismatchedLinksAlone(bool taskbarFoldIdentity)
    {
        using var temp = new TestDirectory();
        var linkPath = temp.File("other.lnk");
        var group = new Group { Name = "Work" };
        var argumentId = taskbarFoldIdentity ? Guid.NewGuid() : group.Id;
        ShellLink.Instance.CreateOrUpdate(linkPath, new ShellLinkData(
            TargetPath: Notepad,
            Arguments: $"--group {argumentId}",
            AppUserModelId: taskbarFoldIdentity ? group.AppUserModelId : "Other.Company.App"));
        var original = File.ReadAllBytes(linkPath);

        ShellLink.Instance.RetargetGroup(linkPath, temp.File("TaskbarFold.exe")).Should().BeFalse();

        File.ReadAllBytes(linkPath).Should().Equal(original);
    }

    private static (string Target, string Arguments, string WorkingDirectory, string Description) ReadLinkLaunch(string path)
    {
        var comObject = new ShellLinkCoClass();
        try
        {
            ((IPersistFile)comObject).Load(path, 0);
            var link = (IShellLinkW)comObject;
            var buffer = new StringBuilder(1024);
            link.GetPath(buffer, buffer.Capacity, nint.Zero, 0);
            var target = buffer.ToString();
            buffer.Clear();
            link.GetArguments(buffer, buffer.Capacity);
            var arguments = buffer.ToString();
            buffer.Clear();
            link.GetWorkingDirectory(buffer, buffer.Capacity);
            var workingDirectory = buffer.ToString();
            buffer.Clear();
            link.GetDescription(buffer, buffer.Capacity);
            return (target, arguments, workingDirectory, buffer.ToString());
        }
        finally
        {
            Marshal.ReleaseComObject(comObject);
        }
    }

    [Fact]
    public void IconExtractor_ProducesAnIconForARealExecutable()
    {
        var image = new IconExtractor().ExtractFromPath(Notepad, 64);

        image.Should().NotBeNull();
        image!.Width.Should().Be(64);
        image.PngBytes.Should().NotBeEmpty();

        // PNG signature, so the bytes really are a decodable image.
        image.PngBytes.Take(4).Should().Equal(0x89, (byte)'P', (byte)'N', (byte)'G');
    }

    [Fact]
    public void IconExtractor_ReturnsNullForANonexistentPath()
    {
        new IconExtractor()
            .ExtractFromPath(@"C:\definitely\not\here\nothing.exe", 32)
            .Should().BeNull();
    }

    [Fact]
    public void TaskbarInfo_DescribesTheTaskbarOfTheMonitorUnderAPoint()
    {
        var layout = TaskbarInfo.Instance.GetLayoutAt(10, 10);

        layout.Should().NotBeNull();
        layout.Dpi.Should().BeGreaterThan(0);
        layout.MonitorBounds.Width.Should().BeGreaterThan(0);
        layout.MonitorBounds.Height.Should().BeGreaterThan(0);
        layout.Thickness.Should().BeGreaterThan(0);
    }

    [Fact]
    public void AppxResolver_EnumeratesInstalledApplications()
    {
        var apps = new AppxResolver().GetInstalledApps();

        // Every Windows install has entries in the Apps folder.
        apps.Should().NotBeEmpty();
        apps.Should().OnlyContain(a => !string.IsNullOrWhiteSpace(a.AppUserModelId));
        apps.Should().Contain(a => a.IsPackaged);
    }

    [Theory]
    [InlineData("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", true)]
    [InlineData(@"C:\Windows\notepad.exe", false)]
    [InlineData("", false)]
    public void IsPackagedAppUserModelId_RecognisesThePackageForm(string aumid, bool expected)
    {
        AppxResolver.IsPackagedAppUserModelId(aumid).Should().Be(expected);
    }
}
