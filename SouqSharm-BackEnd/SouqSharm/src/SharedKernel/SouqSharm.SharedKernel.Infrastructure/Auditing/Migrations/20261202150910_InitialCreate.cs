using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SouqSharm.SharedKernel.Infrastructure.Auditing.Migrations;

/// <inheritdoc />
public partial class _20261202150910_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "audit");

        migrationBuilder.CreateTable(
            name: "audit_entries",
            schema: "audit",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                occurred_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                actor_type = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                action = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                entity_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                entity_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                details = table.Column<string>(type: "jsonb", nullable: true),
                trace_id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                ip_address = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                user_agent = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_audit_entries", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_audit_entries_actor_user_id_occurred_at_utc",
            schema: "audit",
            table: "audit_entries",
            columns: new[] { "actor_user_id", "occurred_at_utc" });

        migrationBuilder.CreateIndex(
            name: "ix_audit_entries_entity_type_entity_id",
            schema: "audit",
            table: "audit_entries",
            columns: new[] { "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_audit_entries_occurred_at_utc",
            schema: "audit",
            table: "audit_entries",
            column: "occurred_at_utc");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "audit_entries",
            schema: "audit");
    }
}
