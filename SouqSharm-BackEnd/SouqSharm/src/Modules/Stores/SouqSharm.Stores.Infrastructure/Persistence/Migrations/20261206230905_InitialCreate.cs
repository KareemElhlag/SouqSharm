using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SouqSharm.Stores.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206230905_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "stores");

        migrationBuilder.CreateSequence(
            name: "store_number_seq",
            schema: "stores",
            startValue: 100001L);

        migrationBuilder.CreateTable(
            name: "store_categories",
            schema: "stores",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                slug = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                name = table.Column<string>(type: "jsonb", nullable: false),
                allows_direct_contact = table.Column<bool>(type: "boolean", nullable: false),
                default_capabilities = table.Column<int>(type: "integer", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_store_categories", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "stores",
            schema: "stores",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                category_id = table.Column<Guid>(type: "uuid", nullable: false),
                capabilities = table.Column<int>(type: "integer", nullable: false),
                currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                profile = table.Column<string>(type: "jsonb", nullable: true),
                allows360media = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                search_text = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                direct_contact_address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                direct_contact_phone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                location_address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                location_latitude = table.Column<double>(type: "double precision", nullable: true),
                location_longitude = table.Column<double>(type: "double precision", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_stores", x => x.id);
                table.ForeignKey(
                    name: "fk_stores_store_categories_category_id",
                    column: x => x.category_id,
                    principalSchema: "stores",
                    principalTable: "store_categories",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "store_media",
            schema: "stores",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                added_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                store_id = table.Column<Guid>(type: "uuid", nullable: true),
                approval_state = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                approval_submitted_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                approval_last_review_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                approval_last_review_decision = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                approval_last_review_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                approval_last_review_reviewer_id = table.Column<Guid>(type: "uuid", nullable: true),
                item_file_key = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                item_kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                item_sort_order = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_store_media", x => x.id);
                table.ForeignKey(
                    name: "fk_store_media_stores_store_id",
                    column: x => x.store_id,
                    principalSchema: "stores",
                    principalTable: "stores",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "store_memberships",
            schema: "stores",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                linked_by = table.Column<Guid>(type: "uuid", nullable: false),
                linked_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                store_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_store_memberships", x => x.id);
                table.ForeignKey(
                    name: "fk_store_memberships_stores_store_id",
                    column: x => x.store_id,
                    principalSchema: "stores",
                    principalTable: "stores",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "store_profile_revisions",
            schema: "stores",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                proposed = table.Column<string>(type: "jsonb", nullable: false),
                submitted_by = table.Column<Guid>(type: "uuid", nullable: false),
                store_id = table.Column<Guid>(type: "uuid", nullable: true),
                approval_state = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                approval_submitted_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                approval_last_review_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                approval_last_review_decision = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                approval_last_review_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                approval_last_review_reviewer_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_store_profile_revisions", x => x.id);
                table.ForeignKey(
                    name: "fk_store_profile_revisions_stores_store_id",
                    column: x => x.store_id,
                    principalSchema: "stores",
                    principalTable: "stores",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "store_status_log",
            schema: "stores",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                from = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                to = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                store_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_store_status_log", x => x.id);
                table.ForeignKey(
                    name: "fk_store_status_log_stores_store_id",
                    column: x => x.store_id,
                    principalSchema: "stores",
                    principalTable: "stores",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ux_store_categories_slug",
            schema: "stores",
            table: "store_categories",
            column: "slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_store_media_store_id",
            schema: "stores",
            table: "store_media",
            column: "store_id");

        migrationBuilder.CreateIndex(
            name: "ux_store_memberships_store_owner",
            schema: "stores",
            table: "store_memberships",
            columns: new[] { "store_id", "role" },
            unique: true,
            filter: "role = 'Owner'");

        migrationBuilder.CreateIndex(
            name: "ux_store_memberships_user_id",
            schema: "stores",
            table: "store_memberships",
            column: "user_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_store_profile_revisions_store_id",
            schema: "stores",
            table: "store_profile_revisions",
            column: "store_id");

        migrationBuilder.CreateIndex(
            name: "ix_store_status_log_store_id",
            schema: "stores",
            table: "store_status_log",
            column: "store_id");

        migrationBuilder.CreateIndex(
            name: "ix_stores_category_id",
            schema: "stores",
            table: "stores",
            column: "category_id");

        migrationBuilder.CreateIndex(
            name: "ix_stores_search_text",
            schema: "stores",
            table: "stores",
            column: "search_text");

        migrationBuilder.CreateIndex(
            name: "ix_stores_status_category_id",
            schema: "stores",
            table: "stores",
            columns: new[] { "status", "category_id" });

        migrationBuilder.CreateIndex(
            name: "ux_stores_number",
            schema: "stores",
            table: "stores",
            column: "number",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "store_media",
            schema: "stores");

        migrationBuilder.DropTable(
            name: "store_memberships",
            schema: "stores");

        migrationBuilder.DropTable(
            name: "store_profile_revisions",
            schema: "stores");

        migrationBuilder.DropTable(
            name: "store_status_log",
            schema: "stores");

        migrationBuilder.DropTable(
            name: "stores",
            schema: "stores");

        migrationBuilder.DropTable(
            name: "store_categories",
            schema: "stores");

        migrationBuilder.DropSequence(
            name: "store_number_seq",
            schema: "stores");
    }
}
