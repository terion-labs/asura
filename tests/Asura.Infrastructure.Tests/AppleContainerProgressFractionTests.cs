namespace Asura.Infrastructure.Tests;

public sealed class AppleContainerProgressFractionTests
{
    [Theory]
    [InlineData("0", 0.0)]
    [InlineData("42", 0.42)]
    [InlineData("100", 1.0)]
    public void Download_percentages_become_fractions(string percent, double expected)
    {
        Assert.Equal(expected, AppleContainerProgressFraction.FromPercent(percent)!.Value, 3);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("250")]
    public void Statuses_without_a_measurable_percentage_stay_indeterminate(string? percent)
    {
        Assert.Null(AppleContainerProgressFraction.FromPercent(percent));
    }
}
