using FluentMigrator;

namespace SpoolManager.Infrastructure.Migrations;

[Migration(21)]
public class M021_MaterialProductAndSizes : Migration
{
    public override void Up()
    {
        // ofd_variant_uuid is OFD's permanent id. ofd_variant_id is derived from names and changes on renames.
        Alter.Table("filament_materials")
            .AddColumn("product_name").AsString(200).Nullable()
            .AddColumn("size_options").AsCustom("TEXT").Nullable()
            .AddColumn("ofd_variant_uuid").AsString(40).Nullable();

        Alter.Table("material_suggestions")
            .AddColumn("product_name").AsString(200).Nullable();

        Alter.Table("spools")
            .AddColumn("nominal_weight_grams").AsInt32().Nullable();
    }

    public override void Down()
    {
        Delete.Column("nominal_weight_grams").FromTable("spools");
        Delete.Column("product_name").FromTable("material_suggestions");
        Delete.Column("ofd_variant_uuid").FromTable("filament_materials");
        Delete.Column("size_options").FromTable("filament_materials");
        Delete.Column("product_name").FromTable("filament_materials");
    }
}
