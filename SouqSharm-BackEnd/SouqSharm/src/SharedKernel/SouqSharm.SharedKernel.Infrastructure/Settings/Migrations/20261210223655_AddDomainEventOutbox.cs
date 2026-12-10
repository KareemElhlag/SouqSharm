using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SouqSharm.SharedKernel.Infrastructure.Settings.Migrations;

/// <inheritdoc />
public partial class _20261210223655_AddDomainEventOutbox : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "domain_event_outbox",
            schema: "platform",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                event_type = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                payload = table.Column<string>(type: "jsonb", nullable: false),
                occurred_on_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                attempts = table.Column<int>(type: "integer", nullable: false),
                next_attempt_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                dispatched_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                last_error = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_domain_event_outbox", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "domain_event_processed",
            schema: "platform",
            columns: table => new
            {
                consumer = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                event_id = table.Column<Guid>(type: "uuid", nullable: false),
                processed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_domain_event_processed", x => new { x.consumer, x.event_id });
            });

        migrationBuilder.CreateIndex(
            name: "ix_domain_event_outbox_next_attempt_at_utc_created_at_utc",
            schema: "platform",
            table: "domain_event_outbox",
            columns: new[] { "next_attempt_at_utc", "created_at_utc" },
            filter: "status = 'Pending'");

        migrationBuilder.CreateIndex(
            name: "ix_domain_event_processed_processed_at_utc",
            schema: "platform",
            table: "domain_event_processed",
            column: "processed_at_utc");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "domain_event_outbox",
            schema: "platform");

        migrationBuilder.DropTable(
            name: "domain_event_processed",
            schema: "platform");
    }
}
