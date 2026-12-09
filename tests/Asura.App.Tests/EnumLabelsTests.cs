using Asura.App.Converters;

namespace Asura.App.Tests;

/// <summary>
/// Every value of every enum shown in a pop-up menu has a vocabulary label, so
/// a member added later fails here instead of showing its identifier.
/// </summary>
public sealed class EnumLabelsTests
{
    [Fact]
    public void Every_member_of_every_displayed_enum_has_a_label()
    {
        using var culture = new CultureScope("en-US");
        var missing = EnumLabels.DisplayedTypes
            .SelectMany(type => Enum.GetValues(type).Cast<Enum>())
            .Where(value => string.IsNullOrWhiteSpace(EnumLabels.For(value)))
            .Select(value => $"{value.GetType().Name}.{value}")
            .ToList();

        Assert.Empty(missing);
    }

    [Fact]
    public void The_list_names_each_type_once()
    {
        Assert.Equal(EnumLabels.DisplayedTypes.Count, EnumLabels.DisplayedTypes.Distinct().Count());
        Assert.All(EnumLabels.DisplayedTypes, type => Assert.True(type.IsEnum, type.Name));
    }
}
