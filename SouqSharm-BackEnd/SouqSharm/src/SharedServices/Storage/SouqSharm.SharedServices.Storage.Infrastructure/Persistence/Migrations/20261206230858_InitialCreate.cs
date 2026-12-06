using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SouqSharm.SharedServices.Storage.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206230858_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "storage");

        migrationBuilder.CreateTable(
            name: "stored_objects",
            schema: "storage",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                purpose = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                owner_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                file_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                size_in_bytes = table.Column<long>(type: "bigint", nullable: false),
                sha256 = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                state = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                attached_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                released_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_stored_objects", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_stored_objects_owner_user_id_state",
            schema: "storage",
            table: "stored_objects",
            columns: new[] { "owner_user_id", "state" });

        migrationBuilder.CreateIndex(
            name: "ix_stored_objects_state_created_at_utc",
            schema: "storage",
            table: "stored_objects",
            columns: new[] { "state", "created_at_utc" });

        migrationBuilder.CreateIndex(
            name: "ux_stored_objects_key",
            schema: "storage",
            table: "stored_objects",
            column: "key",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "stored_objects",
            schema: "storage");
    }
}
