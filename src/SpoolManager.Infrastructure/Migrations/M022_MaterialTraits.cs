using FluentMigrator;

namespace SpoolManager.Infrastructure.Migrations;

[Migration(22)]
public class M022_MaterialTraits : Migration
{
    public override void Up() =>
        Alter.Table("filament_materials").AddColumn("traits").AsString(1000).Nullable();

    public override void Down() =>
        Delete.Column("traits").FromTable("filament_materials");
}
