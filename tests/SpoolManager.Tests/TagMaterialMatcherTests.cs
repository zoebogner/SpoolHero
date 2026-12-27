using SpoolManager.Infrastructure.Services;
using SpoolManager.Shared.Models;

namespace SpoolManager.Tests;

public class TagMaterialMatcherTests
{
    private static FilamentMaterial M(string? product, string hex = "FF0000", decimal width = 1.75m) =>
        new() { Brand = "SUNLU", Type = "PLA", ProductName = product, ColorHex = hex, DiameterMm = width };

    [Theory]
    [InlineData("Plus")]
    [InlineData("plus")]
    [InlineData("+")]
    [InlineData("PLUS ")]
    public void Plus_products_are_found(string subtype)
    {
        var plus = M("PLA+");
        Assert.Same(plus, TagMaterialMatcher.Best([M("APLA"), M("PLA"), M("PLA+ 2.0"), plus], subtype, "FF0000", null));
    }

    [Fact]
    public void Product_counts_more_than_colour()
    {
        var plus = M("PLA+", "00FF00");
        Assert.Same(plus, TagMaterialMatcher.Best([M("PLA"), plus], "Plus", "FF0000", null));
    }

    [Fact]
    public void Unknown_subtype_means_the_plain_type()
    {
        var plain = M("PLA");
        Assert.Same(plain, TagMaterialMatcher.Best([M("Silk PLA"), plain], "Basic", "FF0000", null));
    }

    [Fact]
    public void Without_subtype_the_plain_type_wins_unless_only_another_product_has_the_colour()
    {
        var plain = M("PLA");
        var silk = M("Silk PLA", "00FF00");
        Assert.Same(plain, TagMaterialMatcher.Best([M("Silk PLA"), plain], null, "FF0000", null));
        Assert.Same(silk, TagMaterialMatcher.Best([plain, silk], null, "#00ff00", null));
    }

    [Fact]
    public void Tag_written_by_SpoolHero_finds_the_colour_it_was_written_for()
    {
        // F01010 is written as F72323, the nearest colour of the OpenSpool palette.
        var red = M("PLA+", "F01010");
        Assert.Same(red, TagMaterialMatcher.Best([M("PLA+", "0000FF"), red], "Plus", "F72323", null));
    }

    [Theory]
    [InlineData(null, 1.75)]
    [InlineData(2.85, 2.85)]
    [InlineData(3.0, 2.85)]
    public void Width_picks_the_matching_material(double? onTag, double expected)
    {
        var match = TagMaterialMatcher.Best([M("PLA", width: 2.85m), M("PLA")], null, "FF0000", (decimal?)onTag);
        Assert.Equal((decimal)expected, match!.DiameterMm);
    }

    [Fact]
    public void No_candidates_give_no_match() => Assert.Null(TagMaterialMatcher.Best([], "Plus", "FF0000", null));
}
