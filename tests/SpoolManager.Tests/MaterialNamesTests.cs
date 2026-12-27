using SpoolManager.Shared.Helpers;

namespace SpoolManager.Tests;

public class MaterialNamesTests
{
    [Theory]
    [InlineData("ELEGOO", "PETG", "PETG", "PETG", null)]
    [InlineData("ELEGOO", "PETG", "RAPID PETG", "RAPID PETG", "RAPID")]
    [InlineData("ELEGOO", "PETG", "PETG HF", "PETG HF", "HF")]
    [InlineData("ELEGOO", "PETG", "PETG-CF", "PETG-CF", "CF")]
    [InlineData("SUNLU", "PLA", "Silk 2.0", "PLA Silk 2.0", "Silk 2.0")]
    [InlineData("eSUN", "PLA", "ePLA-Matte", "ePLA-Matte", "Matte")]
    [InlineData("eSUN", "PLA", "PLA+", "PLA+", "Plus")]
    [InlineData("eSUN", "PLA", "PLA+ HS", "PLA+ HS", "Plus HS")]
    [InlineData("123-3D", "PLA", "123-3D Filament PLA", "Filament PLA", null)]
    [InlineData("Polymaker", "PLA", "Polymaker™ PLA Pro", "PLA Pro", "Pro")]
    [InlineData("QIDI Tech", "PPA", "PAHT-GF", "PPA PAHT-GF", "PAHT-GF")]
    [InlineData("Any", "PET", "PETG", "PET PETG", "PETG")]
    [InlineData("Any", "PLA", "Splash", "PLA Splash", "Splash")]
    [InlineData("Any", "PLA", "", "PLA", null)]
    [InlineData("Any", "PLA", null, "PLA", null)]
    [InlineData("Any", "PLA", "Any", "PLA Any", "Any")]
    public void Label_and_variant(string brand, string type, string? product, string label, string? variant)
    {
        Assert.Equal(label, MaterialNames.Label(brand, type, product));
        Assert.Equal(variant, MaterialNames.Variant(brand, type, product));
    }

    [Fact]
    public void Full_name_does_not_repeat_the_brand() =>
        Assert.Equal("Artillery Basic PLA", MaterialNames.Full("Artillery", "PLA", "Artillery Basic PLA"));
}
