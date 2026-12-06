using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SouqSharm.Listings.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206230914_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "listings");

        migrationBuilder.CreateTable(
            name: "product_categories",
            schema: "listings",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                slug = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                name = table.Column<string>(type: "jsonb", nullable: false),
                parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_product_categories", x => x.id);
                table.ForeignKey(
                    name: "fk_product_categories_product_categories_parent_id",
                    column: x => x.parent_id,
                    principalSchema: "listings",
                    principalTable: "product_categories",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "products",
            schema: "listings",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                store_id = table.Column<Guid>(type: "uuid", nullable: false),
                category_id = table.Column<Guid>(type: "uuid", nullable: false),
                content = table.Column<string>(type: "jsonb", nullable: false),
                barcode = table.Column<string>(type: "character varying(14)", maxLength: 14, nullable: true),
                sku = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                base_stock = table.Column<int>(type: "integer", nullable: false),
                is_archived = table.Column<bool>(type: "boolean", nullable: false),
                stock_updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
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
                table.PrimaryKey("pk_products", x => x.id);
                table.CheckConstraint("ck_products_base_stock", "base_stock >= 0");
                table.ForeignKey(
                    name: "fk_products_product_categories_category_id",
                    column: x => x.category_id,
                    principalSchema: "listings",
                    principalTable: "product_categories",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "product_extras",
            schema: "listings",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "jsonb", nullable: false),
                is_available = table.Column<bool>(type: "boolean", nullable: false),
                product_id = table.Column<Guid>(type: "uuid", nullable: true),
                price_amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                price_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_product_extras", x => x.id);
                table.ForeignKey(
                    name: "fk_product_extras_products_product_id",
                    column: x => x.product_id,
                    principalSchema: "listings",
                    principalTable: "products",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "product_offers",
            schema: "listings",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                product_id = table.Column<Guid>(type: "uuid", nullable: false),
                store_id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                value = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                starts_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ends_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                is_cancelled = table.Column<bool>(type: "boolean", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: false),
                approval_state = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                approval_submitted_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                approval_last_review_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                approval_last_review_decision = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                approval_last_review_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                approval_last_review_reviewer_id = table.Column<Guid>(type: "uuid", nullable: true),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_product_offers", x => x.id);
                table.CheckConstraint("ck_product_offers_period", "ends_at_utc > starts_at_utc");
                table.CheckConstraint("ck_product_offers_value", "value > 0");
                table.ForeignKey(
                    name: "fk_product_offers_products_product_id",
                    column: x => x.product_id,
                    principalSchema: "listings",
                    principalTable: "products",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "product_variants",
            schema: "listings",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                color = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                size = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                sku = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                stock = table.Column<int>(type: "integer", nullable: false),
                product_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_product_variants", x => x.id);
                table.CheckConstraint("ck_product_variants_stock", "stock >= 0");
                table.ForeignKey(
                    name: "fk_product_variants_products_product_id",
                    column: x => x.product_id,
                    principalSchema: "listings",
                    principalTable: "products",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "stock_movements",
            schema: "listings",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                variant_id = table.Column<Guid>(type: "uuid", nullable: true),
                delta = table.Column<int>(type: "integer", nullable: false),
                quantity_after = table.Column<int>(type: "integer", nullable: false),
                source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                product_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_stock_movements", x => x.id);
                table.ForeignKey(
                    name: "fk_stock_movements_products_product_id",
                    column: x => x.product_id,
                    principalSchema: "listings",
                    principalTable: "products",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_product_categories_parent_id",
            schema: "listings",
            table: "product_categories",
            column: "parent_id");

        migrationBuilder.CreateIndex(
            name: "ux_product_categories_slug",
            schema: "listings",
            table: "product_categories",
            column: "slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_product_extras_product_id",
            schema: "listings",
            table: "product_extras",
            column: "product_id");

        migrationBuilder.CreateIndex(
            name: "ix_product_offers_ends_at_utc_starts_at_utc",
            schema: "listings",
            table: "product_offers",
            columns: new[] { "ends_at_utc", "starts_at_utc" });

        migrationBuilder.CreateIndex(
            name: "ix_product_offers_product_id_is_cancelled",
            schema: "listings",
            table: "product_offers",
            columns: new[] { "product_id", "is_cancelled" });

        migrationBuilder.CreateIndex(
            name: "ix_product_variants_product_id_sku",
            schema: "listings",
            table: "product_variants",
            columns: new[] { "product_id", "sku" });

        migrationBuilder.CreateIndex(
            name: "ix_products_category_id",
            schema: "listings",
            table: "products",
            column: "category_id");

        migrationBuilder.CreateIndex(
            name: "ix_products_search_text",
            schema: "listings",
            table: "products",
            column: "search_text");

        migrationBuilder.CreateIndex(
            name: "ix_products_store_id_is_archived",
            schema: "listings",
            table: "products",
            columns: new[] { "store_id", "is_archived" });

        migrationBuilder.CreateIndex(
            name: "ix_products_store_id_sku",
            schema: "listings",
            table: "products",
            columns: new[] { "store_id", "sku" });

        migrationBuilder.CreateIndex(
            name: "ix_stock_movements_product_id_at_utc",
            schema: "listings",
            table: "stock_movements",
            columns: new[] { "product_id", "at_utc" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "product_extras",
            schema: "listings");

        migrationBuilder.DropTable(
            name: "product_offers",
            schema: "listings");

        migrationBuilder.DropTable(
            name: "product_variants",
            schema: "listings");

        migrationBuilder.DropTable(
            name: "stock_movements",
            schema: "listings");

        migrationBuilder.DropTable(
            name: "products",
            schema: "listings");

        migrationBuilder.DropTable(
            name: "product_categories",
            schema: "listings");
    }
}
