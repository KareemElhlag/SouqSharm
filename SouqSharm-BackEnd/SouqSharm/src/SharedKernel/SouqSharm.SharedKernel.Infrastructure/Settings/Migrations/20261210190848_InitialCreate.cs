using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SouqSharm.SharedKernel.Infrastructure.Settings.Migrations;

/// <inheritdoc />
public partial class _20261210190848_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "platform");

        migrationBuilder.CreateTable(
            name: "integration_inbox",
            schema: "platform",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                source = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                message_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                payload_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                received_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                processed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                outcome = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_integration_inbox", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "integration_outbox",
            schema: "platform",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                target = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                payload = table.Column<string>(type: "text", nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                attempts = table.Column<int>(type: "integer", nullable: false),
                next_attempt_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                sent_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                last_error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_integration_outbox", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "settings",
            schema: "platform",
            columns: table => new
            {
                key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                value = table.Column<string>(type: "jsonb", nullable: false),
                updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_by = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_settings", x => x.key);
            });

        migrationBuilder.CreateIndex(
            name: "ix_integration_inbox_source_message_id",
            schema: "platform",
            table: "integration_inbox",
            columns: new[] { "source", "message_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_integration_outbox_target_next_attempt_at_utc",
            schema: "platform",
            table: "integration_outbox",
            columns: new[] { "target", "next_attempt_at_utc" },
            filter: "sent_at_utc IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "integration_inbox",
            schema: "platform");

        migrationBuilder.DropTable(
            name: "integration_outbox",
            schema: "platform");

        migrationBuilder.DropTable(
            name: "settings",
            schema: "platform");
    }
}
