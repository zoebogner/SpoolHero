using FluentMigrator;

namespace SpoolManager.Infrastructure.Migrations;

[Migration(23)]
public class M023_SpoolSizes : Migration
{
    public override void Up()
    {
        // A development version of migration 21 already added these columns.
        if (!Schema.Table("filament_materials").Column("size_options").Exists())
            Alter.Table("filament_materials").AddColumn("size_options").AsCustom("TEXT").Nullable();
        if (!Schema.Table("spools").Column("nominal_weight_grams").Exists())
            Alter.Table("spools").AddColumn("nominal_weight_grams").AsInt32().Nullable();
    }

    public override void Down()
    {
        Delete.Column("nominal_weight_grams").FromTable("spools");
        Delete.Column("size_options").FromTable("filament_materials");
    }
}
