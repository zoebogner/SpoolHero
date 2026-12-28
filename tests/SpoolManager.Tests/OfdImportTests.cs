using SpoolManager.Infrastructure.Services;
using SpoolManager.Shared.Helpers;
using SpoolManager.Shared.Models;

namespace SpoolManager.Tests;

public class OfdImportTests
{
    private const string Brands = "id,name\nb1,ELEGOO\n";
    private const string Filaments =
        "id,brand_id,name,material,density,max_print_temperature,min_print_temperature\n" +
        "f1,b1,RAPID PETG,PETG,1.29,250,220\n";

    private static List<OfdVariant> Parse(string variantRows) => OfdCatalog.Parse(Brands, Filaments,
        "id,uuid,filament_id,name,color_hex,moved_from\n" + variantRows);

    private static FilamentMaterial Imported(string variantId, string? uuid = null) => new()
    {
        Id = Guid.NewGuid(), Type = "PETG", Brand = "ELEGOO", OfdVariantId = variantId, OfdVariantUuid = uuid
    };

    [Fact]
    public void Csv_supports_quotes_commas_and_line_breaks()
    {
        var row = Assert.Single(OfdCatalog.ParseCsv("\uFEFFid,name,note\r\n1,\"A, \"\"B\"\"\",\"two\r\nlines\"\r\n"));
        Assert.Equal("1", row["id"]);
        Assert.Equal("A, \"B\"", row["name"]);
        Assert.Equal("two\r\nlines", row["note"]);
    }

    [Fact]
    public void Existing_material_is_filled_in_once_and_keeps_admin_values()
    {
        var v = Assert.Single(Parse("v1,u1,f1,Black,#000000,\n"));
        var m = Imported("v1");
        m.ProductName = "My name";

        Assert.True(OfdMaterialMerger.Fill(m, v));
        Assert.Equal("My name", m.ProductName);
        Assert.False(OfdMaterialMerger.Fill(m, v));
    }

    [Fact]
    public void Renamed_variant_is_found_by_its_permanent_id()
    {
        var m = Imported("old-id", "u1");
        var (v, match) = Assert.Single(OfdMaterialMerger.Match(Parse("new-id,u1,f1,Black,#000000,\n"), [m]));
        Assert.Same(m, match);
        OfdMaterialMerger.Fill(m, v);
        Assert.Equal("new-id", m.OfdVariantId);
    }

    [Fact]
    public void Merged_variant_takes_over_the_old_material_only_if_it_has_none()
    {
        var variants = Parse("v1,u1,f1,Black,#000000,\"[\"\"u0\"\"]\"\n");
        var old = Imported("v0", "u0");
        var current = Imported("v1", "u1");

        Assert.Same(old, Assert.Single(OfdMaterialMerger.Match(variants, [old])).Existing);
        Assert.Same(current, Assert.Single(OfdMaterialMerger.Match(variants, [old, current])).Existing);
    }

    // OFD renamed "Red" (u1) to "Crimson" and added another "Red" (u2), which got the old id.
    private const string Crimson = "crimson,u1,f1,Crimson,#990000,\n";
    private const string NewRed = "red,u2,f1,Red,#FF0000,\n";

    [Theory]
    [InlineData(Crimson + NewRed)]
    [InlineData(NewRed + Crimson)]
    public void Reused_id_does_not_take_a_material_with_another_uuid(string rows)
    {
        var old = Imported("red", "u1");
        var pairs = OfdMaterialMerger.Match(Parse(rows), [old]);
        Assert.Equal(2, pairs.Count);
        Assert.Same(old, pairs.Single(p => p.Variant.Uuid == "u1").Existing);
        Assert.Null(pairs.Single(p => p.Variant.Uuid == "u2").Existing);
    }

    [Fact]
    public void Same_id_is_the_same_filament_if_ofd_no_longer_lists_the_old_uuid()
    {
        var old = Imported("red", "u0");
        Assert.Same(old, OfdMaterialMerger.Match(Parse(Crimson + NewRed), [old]).Single(p => p.Variant.Uuid == "u2").Existing);
    }

    [Theory]
    [InlineData("u1", "u2")]
    [InlineData("u2", "u1")]
    public void Merged_material_does_not_go_to_a_variant_that_reuses_its_id(string first, string second)
    {
        var rows = new Dictionary<string, string>
        {
            ["u1"] = "crimson,u1,f1,Crimson,#990000,\"[\"\"u0\"\"]\"\n",
            ["u2"] = NewRed
        };
        var old = Imported("red", "u0");
        var pairs = OfdMaterialMerger.Match(Parse(rows[first] + rows[second]), [old]);
        Assert.Equal("u1", Assert.Single(pairs, p => p.Existing == old).Variant.Uuid);
    }

    [Fact]
    public void Tag_contains_the_variant_only_if_there_is_one()
    {
        var service = new OpenSpoolService();
        var m = new FilamentMaterial { Type = "PETG", Brand = "ELEGOO", ProductName = "PETG-CF" };
        Assert.Contains("\"subtype\":\"CF\"", service.ToJson(m));
        m.ProductName = "PETG";
        Assert.DoesNotContain("subtype", service.ToJson(m));
    }

    [Fact]
    public void Traits_of_a_colour_override_those_of_the_filament()
    {
        var v = Assert.Single(OfdCatalog.Parse(Brands,
            "id,brand_id,name,material,traits\nf1,b1,RAPID PETG,PETG,\"{\"\"matte\"\": true, \"\"abrasive\"\": true}\"\n",
            "id,filament_id,name,traits\nv1,f1,Black,\"{\"\"high_flow\"\": true, \"\"matte\"\": false}\"\n"));
        Assert.Equal(["abrasive", "high_flow"], v.Traits);
        Assert.Equal("abrasive,high_flow", OfdMaterialMerger.Create(v).Traits);
    }

    [Fact]
    public void Sync_adds_and_removes_traits_of_existing_materials()
    {
        var m = Imported("v1", "u1");
        m.Traits = "silk";
        var v = Assert.Single(Parse("v1,u1,f1,Black,#000000,\n"));
        Assert.True(OfdMaterialMerger.Fill(m, v));
        Assert.Null(m.Traits);
    }
}
