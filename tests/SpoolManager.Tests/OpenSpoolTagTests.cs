using System.Globalization;
using SpoolManager.Infrastructure.Services;
using SpoolManager.Shared.Models;

namespace SpoolManager.Tests;

public class OpenSpoolTagTests
{
    [Fact]
    public void Unusual_subtype_does_not_make_the_tag_unreadable()
    {
        var result = new OpenSpoolService().FromJson("{\"protocol\":\"openspool\",\"type\":\"PLA\",\"brand\":\"X\",\"subtype\":5}");
        Assert.True(result.IsValid);
        Assert.Equal("X", result.Material!.Brand);
    }

    [Theory]
    [InlineData("2.85", "2.85")]
    [InlineData("\"2.85\"", "2.85")]
    [InlineData("\"2,85 mm\"", "2.85")]
    [InlineData("\"1.75mm\"", "1.75")]
    [InlineData("\"\"", "1.75")]
    [InlineData("\"n/a\"", "1.75")]
    [InlineData("null", "1.75")]
    [InlineData("[1]", "1.75")]
    public void Unusual_diameter_does_not_make_the_tag_unreadable(string diameter, string expected)
    {
        var result = new OpenSpoolService().FromJson(
            $"{{\"protocol\":\"openspool\",\"type\":\"PLA\",\"brand\":\"X\",\"diameter\":{diameter}}}");
        Assert.True(result.IsValid);
        Assert.Equal("X", result.Material!.Brand);
        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), result.Material.DiameterMm);
    }

    [Fact]
    public void Width_is_written_as_a_number_and_only_if_unusual()
    {
        var service = new OpenSpoolService();
        Assert.Contains("\"diameter\":2.85", service.ToJson(new FilamentMaterial { DiameterMm = 2.85m }));
        Assert.DoesNotContain("diameter", service.ToJson(new FilamentMaterial { DiameterMm = 1.75m }));
    }
}
