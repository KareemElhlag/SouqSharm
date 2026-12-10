using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SouqSharm.Stores.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261210190901_AddStoreAddressPublished : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "address_published",
            schema: "stores",
            table: "stores",
            type: "boolean",
            nullable: false,
            defaultValue: false);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "address_published",
            schema: "stores",
            table: "stores");
    }
}
