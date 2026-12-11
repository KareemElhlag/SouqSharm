using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SouqSharm.SharedKernel.Infrastructure.Settings.Migrations;

/// <inheritdoc />
public partial class _20261211090845_AddDomainEventOutboxRetention : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "dead_at_utc",
            schema: "platform",
            table: "domain_event_outbox",
            type: "timestamp with time zone",
            nullable: true);

        // Backfill: Dead rows stored before this column existed get their scheduled final-attempt time as the
        // death time (the closest recorded proxy), so their 90-day retention window is measured, not infinite.
        migrationBuilder.Sql(
            "UPDATE platform.domain_event_outbox SET dead_at_utc = next_attempt_at_utc WHERE status = 'Dead' AND dead_at_utc IS NULL;");

        migrationBuilder.CreateIndex(
            name: "ix_domain_event_outbox_dead_at_utc",
            schema: "platform",
            table: "domain_event_outbox",
            column: "dead_at_utc",
            filter: "status = 'Dead'");

        migrationBuilder.CreateIndex(
            name: "ix_domain_event_outbox_dispatched_at_utc",
            schema: "platform",
            table: "domain_event_outbox",
            column: "dispatched_at_utc",
            filter: "status = 'Dispatched'");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_domain_event_outbox_dead_at_utc",
            schema: "platform",
            table: "domain_event_outbox");

        migrationBuilder.DropIndex(
            name: "ix_domain_event_outbox_dispatched_at_utc",
            schema: "platform",
            table: "domain_event_outbox");

        migrationBuilder.DropColumn(
            name: "dead_at_utc",
            schema: "platform",
            table: "domain_event_outbox");
    }
}
