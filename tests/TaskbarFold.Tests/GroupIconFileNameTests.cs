using FluentAssertions;
using TaskbarFold.Core.Interop;
using TaskbarFold.Core.Models;
using Xunit;

namespace TaskbarFold.Tests;

public sealed class GroupIconFileNameTests
{
    private static Group Sample() => new()
    {
        Id = Guid.Parse("036fea16-18be-4690-88e7-02cec8765393"),
        Name = "AI",
        Background = "#8C66E2",
        Emoji = "\U0001F680",
    };

    [Fact]
    public void IconFileName_IsTheSameForTheSameAppearance()
    {
        // The regression this guards: the name used to come from the rendered pixels, so
        // two runs that drew the tile differently swapped the file under a pinned button.
        GroupIdentity.IconFileNameFor(Sample()).Should().Be(GroupIdentity.IconFileNameFor(Sample()));
    }

    [Fact]
    public void IconFileName_StartsWithTheGroupId()
    {
        // PinService finds and prunes a group's icons by this prefix.
        GroupIdentity.IconFileNameFor(Sample())
            .Should().MatchRegex("^036fea1618be469088e702cec8765393-[0-9a-f]{8}\\.ico$");
    }

    [Fact]
    public void IconFileName_ChangesWhenTheAppearanceChanges()
    {
        var original = GroupIdentity.IconFileNameFor(Sample());

        var otherEmoji = Sample();
        otherEmoji.Emoji = "\U0001F310";

        var otherColour = Sample();
        otherColour.Background = "#4C85E2";

        var renamed = Sample();
        renamed.Name = "Tools";

        GroupIdentity.IconFileNameFor(otherEmoji).Should().NotBe(original);
        GroupIdentity.IconFileNameFor(otherColour).Should().NotBe(original);
        GroupIdentity.IconFileNameFor(renamed).Should().NotBe(original);
    }

    [Fact]
    public void IconFileName_ChangesWhenACustomImageIsEditedInPlace()
    {
        var group = Sample();
        group.IconPath = @"C:\Pictures\ai.png";

        GroupIdentity.IconFileNameFor(group, "100|2048")
            .Should().NotBe(GroupIdentity.IconFileNameFor(group, "200|2048"));
    }

    [Fact]
    public void EmojiRendering_WorksWhereverTheEmojiFontIsInstalled()
    {
        // The other emoji tests return early when rendering is unavailable, which is how a
        // broken interop declaration went unnoticed: rendering failed and every test passed.
        var font = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "seguiemj.ttf");
        if (!File.Exists(font))
        {
            return;
        }

        EmojiRenderer.IsSupported.Should().BeTrue();

        for (var attempt = 0; attempt < 50; attempt++)
        {
            using var bitmap = EmojiRenderer.Render("\U0001F680", 32 + attempt);
            bitmap.Should().NotBeNull($"attempt {attempt} should render");
        }
    }
}
