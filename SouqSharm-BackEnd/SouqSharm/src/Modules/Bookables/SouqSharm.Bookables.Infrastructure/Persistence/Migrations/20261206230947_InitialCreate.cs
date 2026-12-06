using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SouqSharm.Bookables.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206230947_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "bookables");

        migrationBuilder.CreateSequence(
            name: "booking_number_seq",
            schema: "bookables",
            startValue: 100001L);

        migrationBuilder.CreateTable(
            name: "bookable_categories",
            schema: "bookables",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                slug = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                name = table.Column<string>(type: "jsonb", nullable: false),
                parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_bookable_categories", x => x.id);
                table.ForeignKey(
                    name: "fk_bookable_categories_bookable_categories_parent_id",
                    column: x => x.parent_id,
                    principalSchema: "bookables",
                    principalTable: "bookable_categories",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "booking_requests",
            schema: "bookables",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                idempotency_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                customer_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                customer_language = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                store_id = table.Column<Guid>(type: "uuid", nullable: false),
                store_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                bookable_id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                bookable_name = table.Column<string>(type: "jsonb", nullable: false),
                date = table.Column<DateOnly>(type: "date", nullable: true),
                time = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                people = table.Column<int>(type: "integer", nullable: false),
                price_unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                options = table.Column<string>(type: "jsonb", nullable: false),
                status_log = table.Column<string>(type: "jsonb", nullable: false),
                total_amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                total_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                unit_price_amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                unit_price_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_booking_requests", x => x.id);
                table.CheckConstraint("ck_booking_requests_people", "people > 0");
            });

        migrationBuilder.CreateTable(
            name: "bookables",
            schema: "bookables",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                store_id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                category_id = table.Column<Guid>(type: "uuid", nullable: false),
                content = table.Column<string>(type: "jsonb", nullable: false),
                price_unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                duration_minutes = table.Column<int>(type: "integer", nullable: true),
                delivery_mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                latitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                longitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                area_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                details = table.Column<string>(type: "jsonb", nullable: false),
                details_version = table.Column<int>(type: "integer", nullable: false),
                last_intake_on = table.Column<DateOnly>(type: "date", nullable: true),
                is_archived = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                search_text = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                media = table.Column<string>(type: "jsonb", nullable: false),
                approval_state = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                approval_submitted_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                approval_last_review_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                approval_last_review_decision = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                approval_last_review_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                approval_last_review_reviewer_id = table.Column<Guid>(type: "uuid", nullable: true),
                price_amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                price_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_bookables", x => x.id);
                table.CheckConstraint("ck_bookables_duration", "duration_minutes IS NULL OR duration_minutes > 0");
                table.ForeignKey(
                    name: "fk_bookables_bookable_categories_category_id",
                    column: x => x.category_id,
                    principalSchema: "bookables",
                    principalTable: "bookable_categories",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_bookable_categories_parent_id",
            schema: "bookables",
            table: "bookable_categories",
            column: "parent_id");

        migrationBuilder.CreateIndex(
            name: "ux_bookable_categories_kind_slug",
            schema: "bookables",
            table: "bookable_categories",
            columns: new[] { "kind", "slug" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_bookables_category_id",
            schema: "bookables",
            table: "bookables",
            column: "category_id");

        migrationBuilder.CreateIndex(
            name: "ix_bookables_kind_area_code",
            schema: "bookables",
            table: "bookables",
            columns: new[] { "kind", "area_code" });

        migrationBuilder.CreateIndex(
            name: "ix_bookables_last_intake_on",
            schema: "bookables",
            table: "bookables",
            column: "last_intake_on");

        migrationBuilder.CreateIndex(
            name: "ix_bookables_search_text",
            schema: "bookables",
            table: "bookables",
            column: "search_text");

        migrationBuilder.CreateIndex(
            name: "ix_bookables_store_id_kind",
            schema: "bookables",
            table: "bookables",
            columns: new[] { "store_id", "kind" });

        migrationBuilder.CreateIndex(
            name: "ix_booking_requests_customer_id_created_at_utc",
            schema: "bookables",
            table: "booking_requests",
            columns: new[] { "customer_id", "created_at_utc" });

        migrationBuilder.CreateIndex(
            name: "ix_booking_requests_status_created_at_utc",
            schema: "bookables",
            table: "booking_requests",
            columns: new[] { "status", "created_at_utc" });

        migrationBuilder.CreateIndex(
            name: "ix_booking_requests_store_id_created_at_utc",
            schema: "bookables",
            table: "booking_requests",
            columns: new[] { "store_id", "created_at_utc" });

        migrationBuilder.CreateIndex(
            name: "ux_booking_requests_customer_key",
            schema: "bookables",
            table: "booking_requests",
            columns: new[] { "customer_id", "idempotency_key" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_booking_requests_number",
            schema: "bookables",
            table: "booking_requests",
            column: "number",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "bookables",
            schema: "bookables");

        migrationBuilder.DropTable(
            name: "booking_requests",
            schema: "bookables");

        migrationBuilder.DropTable(
            name: "bookable_categories",
            schema: "bookables");

        migrationBuilder.DropSequence(
            name: "booking_number_seq",
            schema: "bookables");
    }
}
