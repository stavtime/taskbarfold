using FluentAssertions;
using TaskbarFold.Core.Localization;
using Xunit;

namespace TaskbarFold.Tests;

public sealed class TextTests
{
    [Theory]
    [InlineData(1, "ярлык")]
    [InlineData(2, "ярлыка")]
    [InlineData(4, "ярлыка")]
    [InlineData(5, "ярлыков")]
    [InlineData(11, "ярлыков")]
    [InlineData(12, "ярлыков")]
    [InlineData(14, "ярлыков")]
    [InlineData(21, "ярлык")]
    [InlineData(22, "ярлыка")]
    [InlineData(25, "ярлыков")]
    [InlineData(111, "ярлыков")]
    [InlineData(0, "ярлыков")]
    public void RussianPlural_PicksTheFormByTheLastDigits(int count, string expected)
    {
        Text.RussianPlural(count, "ярлык", "ярлыка", "ярлыков").Should().Be(expected);
    }
}
