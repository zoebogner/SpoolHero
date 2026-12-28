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

    private static List<OfdVariant> Parse(string variantRows, string sizeRows) => OfdCatalog.Parse(Brands, Filaments,
        "id,uuid,filament_id,name,color_hex,moved_from\n" + variantRows,
        "id,variant_id,filament_weight,diameter,empty_spool_weight,container_material,spool_refill\n" + sizeRows);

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
    public void Single_size_becomes_the_material_weight()
    {
        var m = OfdMaterialMerger.Create(Assert.Single(Parse("v1,u1,f1,Black,#000000,\n", "s1,v1,1000,1.75,153,,\n")));
        Assert.Equal("RAPID PETG", m.ProductName);
        Assert.Equal((1000, 153), (m.WeightGrams, m.SpoolWeightGrams));
        Assert.Equal("u1", m.OfdVariantUuid);
    }

    [Fact]
    public void Several_sizes_are_offered_instead_of_guessed()
    {
        var m = OfdMaterialMerger.Create(Assert.Single(Parse("v1,u1,f1,Black,#000000,\n",
            "s1,v1,3000,1.75,317,,\ns2,v1,250,1.75,60,,\ns3,v1,1000,1.75,153,,\ns4,v1,1000,1.75,,refill,\n")));
        Assert.Null(m.WeightGrams);
        Assert.Equal([(250, 60), (1000, 153), (3000, 317)],
            SpoolSizes.Parse(m.SizeOptions).Select(s => (s.WeightGrams, s.SpoolWeightGrams)));
    }

    [Fact]
    public void Contradicting_empty_weights_are_left_out()
    {
        var v = Assert.Single(Parse("v1,u1,f1,Black,#000000,\n", "s1,v1,1000,1.75,153,,\ns2,v1,1000,1.75,216,,\n"));
        Assert.Null(Assert.Single(v.Sizes).SpoolWeightGrams);
    }

    [Fact]
    public void Existing_material_is_filled_in_once_and_keeps_admin_values()
    {
        var v = Assert.Single(Parse("v1,u1,f1,Black,#000000,\n", "s1,v1,1000,1.75,153,,\n"));
        var m = Imported("v1");
        m.ProductName = "My name";
        m.WeightGrams = 750;

        Assert.True(OfdMaterialMerger.Fill(m, v));
        Assert.Equal("My name", m.ProductName);
        Assert.Equal(750, m.WeightGrams);
        Assert.Null(m.SpoolWeightGrams);
        Assert.False(OfdMaterialMerger.Fill(m, v));
    }

    [Fact]
    public void Renamed_variant_is_found_by_its_permanent_id()
    {
        var m = Imported("old-id", "u1");
        var (v, match) = Assert.Single(OfdMaterialMerger.Match(Parse("new-id,u1,f1,Black,#000000,\n", ""), [m]));
        Assert.Same(m, match);
        OfdMaterialMerger.Fill(m, v);
        Assert.Equal("new-id", m.OfdVariantId);
    }

    [Fact]
    public void Merged_variant_takes_over_the_old_material_only_if_it_has_none()
    {
        var variants = Parse("v1,u1,f1,Black,#000000,\"[\"\"u0\"\"]\"\n", "");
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
        var pairs = OfdMaterialMerger.Match(Parse(rows, ""), [old]);
        Assert.Equal(2, pairs.Count);
        Assert.Same(old, pairs.Single(p => p.Variant.Uuid == "u1").Existing);
        Assert.Null(pairs.Single(p => p.Variant.Uuid == "u2").Existing);
    }

    [Theory]
    [InlineData(Crimson + NewRed)]
    [InlineData(NewRed + Crimson)]
    public void Reused_id_does_not_take_a_material_in_another_width_either(string rows)
    {
        // Only sold in 2.85 mm by now, so the material is no match but still belongs to u1.
        var old = Imported("red", "u1");
        var pairs = OfdMaterialMerger.Match(Parse(rows, "s1,crimson,2300,2.85,,,\ns2,red,2300,2.85,,,\n"), [old]);
        Assert.Equal("u1", pairs.Single(p => p.Existing == old).Variant.Uuid);
        Assert.Equal(["u1", "u2"], pairs.Where(p => p.Existing == null).Select(p => p.Variant.Uuid).Order());
    }

    [Fact]
    public void Same_id_is_the_same_filament_if_ofd_no_longer_lists_the_old_uuid()
    {
        var old = Imported("red", "u0");
        Assert.Same(old, OfdMaterialMerger.Match(Parse(Crimson + NewRed, ""), [old]).Single(p => p.Variant.Uuid == "u2").Existing);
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
        var pairs = OfdMaterialMerger.Match(Parse(rows[first] + rows[second], ""), [old]);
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
            "id,filament_id,name,traits\nv1,f1,Black,\"{\"\"high_flow\"\": true, \"\"matte\"\": false}\"\n", ""));
        Assert.Equal(["abrasive", "high_flow"], v.Traits);
        Assert.Equal("abrasive,high_flow", OfdMaterialMerger.Create(v).Traits);
    }

    [Fact]
    public void Sync_adds_and_removes_traits_of_existing_materials()
    {
        var m = Imported("v1", "u1");
        m.Traits = "silk";
        var v = Assert.Single(Parse("v1,u1,f1,Black,#000000,\n", ""));
        Assert.True(OfdMaterialMerger.Fill(m, v));
        Assert.Null(m.Traits);
    }

    private const string TwoWidths = "s1,v1,1000,1.75,153,,\ns2,v1,2300,2.85,,,\n";

    [Fact]
    public void Every_width_becomes_its_own_material()
    {
        var variants = Parse("v1,u1,f1,Black,#000000,\n", TwoWidths);
        Assert.Equal([(1.75m, 1000), (2.85m, 2300)],
            variants.Select(OfdMaterialMerger.Create).Select(m => (m.DiameterMm, m.WeightGrams ?? 0)));
    }

    [Fact]
    public void Existing_material_keeps_its_width_and_only_the_other_one_is_new()
    {
        var old = Imported("v1");
        var pairs = OfdMaterialMerger.Match(Parse("v1,u1,f1,Black,#000000,\n", TwoWidths), [old]);
        Assert.Same(old, pairs.Single(p => p.Variant.DiameterMm == 1.75m).Existing);
        Assert.Null(pairs.Single(p => p.Variant.DiameterMm == 2.85m).Existing);

        OfdMaterialMerger.Fill(old, pairs[0].Variant);
        var other = OfdMaterialMerger.Create(pairs[1].Variant);
        Assert.All(OfdMaterialMerger.Match([.. pairs.Select(p => p.Variant)], [other, old]),
            p => Assert.False(OfdMaterialMerger.Fill(p.Existing!, p.Variant)));
    }

    [Fact]
    public void Wrong_width_of_an_early_import_is_corrected()
    {
        var old = Imported("v1");
        var (v, match) = Assert.Single(OfdMaterialMerger.Match(Parse("v1,u1,f1,Black,#000000,\n", "s1,v1,2300,2.85,,,\n"), [old]));
        Assert.Same(old, match);
        OfdMaterialMerger.Fill(old, v);
        Assert.Equal((2.85m, 2300), (old.DiameterMm, old.WeightGrams));
    }

    [Theory]
    [InlineData(TwoWidths, 1.75, 3)]
    [InlineData("s1,v1,2300,2.85,,,\n", 2.85, 2)]
    public void Copies_from_overlapping_syncs_get_the_right_width(string sizes, double width, int materials)
    {
        var variants = Parse("v1,u1,f1,Black,#000000,\n", sizes);
        FilamentMaterial[] copies = [Imported("v1"), Imported("v1")];
        var pairs = OfdMaterialMerger.Match(variants, copies);
        Assert.Equal(materials, pairs.Count);
        foreach (var (variant, existing) in pairs.Where(p => p.Existing != null))
            OfdMaterialMerger.Fill(existing!, variant);
        Assert.All(copies, m => Assert.Equal((decimal)width, m.DiameterMm));

        FilamentMaterial[] all = [.. pairs.Select(p => p.Existing ?? OfdMaterialMerger.Create(p.Variant))];
        Assert.All(OfdMaterialMerger.Match(variants, all), p => Assert.False(OfdMaterialMerger.Fill(p.Existing!, p.Variant)));
    }

    [Fact]
    public void Copies_from_overlapping_syncs_get_the_weight_of_their_width()
    {
        FilamentMaterial[] copies = [Imported("v1"), Imported("v1")];
        foreach (var (variant, existing) in OfdMaterialMerger.Match(Parse("v1,u1,f1,Black,#000000,\n", TwoWidths), copies).Where(p => p.Existing != null))
            OfdMaterialMerger.Fill(existing!, variant);
        Assert.All(copies, m => Assert.Equal((1000, 153), (m.WeightGrams, m.SpoolWeightGrams)));
    }

    [Fact]
    public void Width_an_admin_sets_back_is_not_corrected_again()
    {
        var variants = Parse("v1,u1,f1,Black,#000000,\n", "s1,v1,2300,2.85,,,\n");
        var m = Imported("v1");
        OfdMaterialMerger.Fill(m, variants[0]);
        Assert.Equal(2.85m, m.DiameterMm);

        m.DiameterMm = 1.75m;
        OfdMaterialMerger.Fill(m, variants[0]);
        Assert.Equal(1.75m, m.DiameterMm);

        var (v, _) = Assert.Single(OfdMaterialMerger.Match(variants, [m]), p => p.Existing == m);
        OfdMaterialMerger.Fill(m, v);
        Assert.Equal(1.75m, m.DiameterMm);
    }

    [Fact]
    public void Material_stays_1_75_if_ofd_stops_listing_that_width()
    {
        var old = Imported("v1", "u1");
        old.SizeOptions = SpoolSizes.Serialize([new() { WeightGrams = 1000 }]);
        var pairs = OfdMaterialMerger.Match(Parse("v1,u1,f1,Black,#000000,\n", "s1,v1,2300,2.85,,,\n"), [old]);
        Assert.Equal(2, pairs.Count);
        Assert.Null(pairs[0].Existing);
        OfdMaterialMerger.Fill(old, pairs[1].Variant);
        Assert.Equal((1.75m, 1000), (old.DiameterMm, Assert.Single(SpoolSizes.Parse(old.SizeOptions)).WeightGrams));
    }

    [Fact]
    public void Width_rounded_by_an_admin_is_not_duplicated()
    {
        var m = Imported("v1", "u1");
        m.DiameterMm = 3m;
        var (v, match) = Assert.Single(OfdMaterialMerger.Match(Parse("v1,u1,f1,Black,#000000,\n", "s1,v1,2300,2.85,,,\n"), [m]));
        Assert.Same(m, match);
        OfdMaterialMerger.Fill(m, v);
        Assert.Equal(3m, m.DiameterMm);
    }

    [Theory]
    [InlineData(1.75, "")]
    [InlineData(2.85, " 2.85 mm")]
    [InlineData(0, "")]
    public void Only_unusual_widths_are_named(double mm, string expected) =>
        Assert.Equal(expected, MaterialNames.WidthSuffix((decimal)mm));
}
