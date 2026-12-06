using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SouqSharm.Commerce.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261206230937_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "commerce");

        migrationBuilder.CreateSequence(
            name: "order_number_seq",
            schema: "commerce",
            startValue: 100001L);

        migrationBuilder.CreateTable(
            name: "carts",
            schema: "commerce",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_carts", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "order_requests",
            schema: "commerce",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                checkout_id = table.Column<Guid>(type: "uuid", nullable: false),
                idempotency_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                customer_name = table.Column<string>(type: "character varying(201)", maxLength: 201, nullable: false),
                customer_language = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                store_id = table.Column<Guid>(type: "uuid", nullable: false),
                store_number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                store_name = table.Column<string>(type: "jsonb", nullable: true),
                currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                stock_released = table.Column<bool>(type: "boolean", nullable: false),
                discount_amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                discount_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                subtotal_amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                subtotal_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                total_amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                total_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_order_requests", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "cart_lines",
            schema: "commerce",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                product_id = table.Column<Guid>(type: "uuid", nullable: false),
                variant_id = table.Column<Guid>(type: "uuid", nullable: true),
                store_id = table.Column<Guid>(type: "uuid", nullable: false),
                quantity = table.Column<int>(type: "integer", nullable: false),
                added_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                cart_id = table.Column<Guid>(type: "uuid", nullable: true),
                extra_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                unit_price_seen_amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                unit_price_seen_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_cart_lines", x => x.id);
                table.CheckConstraint("ck_cart_lines_quantity", "quantity > 0");
                table.ForeignKey(
                    name: "fk_cart_lines_carts_cart_id",
                    column: x => x.cart_id,
                    principalSchema: "commerce",
                    principalTable: "carts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "order_request_lines",
            schema: "commerce",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                product_id = table.Column<Guid>(type: "uuid", nullable: false),
                variant_id = table.Column<Guid>(type: "uuid", nullable: true),
                name = table.Column<string>(type: "jsonb", nullable: false),
                variant_label = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                quantity = table.Column<int>(type: "integer", nullable: false),
                order_request_id = table.Column<Guid>(type: "uuid", nullable: true),
                extras = table.Column<string>(type: "jsonb", nullable: false),
                discount_amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                discount_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                extras_unit_price_amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                extras_unit_price_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                subtotal_amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                subtotal_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                total_amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                total_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                unit_discount_amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                unit_discount_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                unit_price_amount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                unit_price_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_order_request_lines", x => x.id);
                table.ForeignKey(
                    name: "fk_order_request_lines_orders_order_request_id",
                    column: x => x.order_request_id,
                    principalSchema: "commerce",
                    principalTable: "order_requests",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "order_status_log",
            schema: "commerce",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                from = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                to = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                order_request_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_order_status_log", x => x.id);
                table.ForeignKey(
                    name: "fk_order_status_log_order_requests_order_request_id",
                    column: x => x.order_request_id,
                    principalSchema: "commerce",
                    principalTable: "order_requests",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_cart_lines_cart_id",
            schema: "commerce",
            table: "cart_lines",
            column: "cart_id");

        migrationBuilder.CreateIndex(
            name: "ux_carts_customer_type",
            schema: "commerce",
            table: "carts",
            columns: new[] { "customer_id", "type" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_order_request_lines_order_request_id",
            schema: "commerce",
            table: "order_request_lines",
            column: "order_request_id");

        migrationBuilder.CreateIndex(
            name: "ix_order_requests_customer_id_created_at_utc",
            schema: "commerce",
            table: "order_requests",
            columns: new[] { "customer_id", "created_at_utc" });

        migrationBuilder.CreateIndex(
            name: "ix_order_requests_status_created_at_utc",
            schema: "commerce",
            table: "order_requests",
            columns: new[] { "status", "created_at_utc" });

        migrationBuilder.CreateIndex(
            name: "ix_order_requests_store_id_created_at_utc",
            schema: "commerce",
            table: "order_requests",
            columns: new[] { "store_id", "created_at_utc" });

        migrationBuilder.CreateIndex(
            name: "ux_order_requests_customer_key_store",
            schema: "commerce",
            table: "order_requests",
            columns: new[] { "customer_id", "idempotency_key", "store_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_order_requests_number",
            schema: "commerce",
            table: "order_requests",
            column: "number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_order_status_log_order_request_id",
            schema: "commerce",
            table: "order_status_log",
            column: "order_request_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "cart_lines",
            schema: "commerce");

        migrationBuilder.DropTable(
            name: "order_request_lines",
            schema: "commerce");

        migrationBuilder.DropTable(
            name: "order_status_log",
            schema: "commerce");

        migrationBuilder.DropTable(
            name: "carts",
            schema: "commerce");

        migrationBuilder.DropTable(
            name: "order_requests",
            schema: "commerce");

        migrationBuilder.DropSequence(
            name: "order_number_seq",
            schema: "commerce");
    }
}
