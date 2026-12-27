using SpoolManager.Infrastructure.Services;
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
