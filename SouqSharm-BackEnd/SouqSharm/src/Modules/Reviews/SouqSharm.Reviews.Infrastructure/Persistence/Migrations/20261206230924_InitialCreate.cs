using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SouqSharm.Reviews.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206230924_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "reviews");

        migrationBuilder.CreateTable(
            name: "rating_summaries",
            schema: "reviews",
            columns: table => new
            {
                target = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                target_id = table.Column<Guid>(type: "uuid", nullable: false),
                count = table.Column<int>(type: "integer", nullable: false),
                sum = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_rating_summaries", x => new { x.target, x.target_id });
            });

        migrationBuilder.CreateTable(
            name: "reviews",
            schema: "reviews",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                target = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                target_id = table.Column<Guid>(type: "uuid", nullable: false),
                store_id = table.Column<Guid>(type: "uuid", nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                rating = table.Column<int>(type: "integer", nullable: false),
                comment = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                edited_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                is_removed = table.Column<bool>(type: "boolean", nullable: false),
                removed_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                removed_by = table.Column<Guid>(type: "uuid", nullable: true),
                removed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_reviews", x => x.id);
                table.CheckConstraint("ck_reviews_rating", "rating between 1 and 5");
            });

        migrationBuilder.CreateIndex(
            name: "ix_reviews_store_id_created_at_utc",
            schema: "reviews",
            table: "reviews",
            columns: new[] { "store_id", "created_at_utc" });

        migrationBuilder.CreateIndex(
            name: "ix_reviews_target_target_id_created_at_utc",
            schema: "reviews",
            table: "reviews",
            columns: new[] { "target", "target_id", "created_at_utc" });

        migrationBuilder.CreateIndex(
            name: "ux_reviews_target_customer",
            schema: "reviews",
            table: "reviews",
            columns: new[] { "target", "target_id", "customer_id" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "rating_summaries",
            schema: "reviews");

        migrationBuilder.DropTable(
            name: "reviews",
            schema: "reviews");
    }
}
