using System;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Kroren.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class PaymentsAuditPrinting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "audit_logs",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    staff_id = table.Column<int>(type: "integer", nullable: false),
                    entity_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    entity_id = table.Column<int>(type: "integer", nullable: false),
                    action = table.Column<string>(type: "text", nullable: false),
                    old_value = table.Column<JsonDocument>(type: "jsonb", nullable: true),
                    new_value = table.Column<JsonDocument>(type: "jsonb", nullable: true),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_logs", x => x.id);
                    table.CheckConstraint("ck_audit_logs_action", "action IN ('OrderApproved', 'OrderRejected', 'OrderItemsChanged', 'OrderCancelled', 'PaymentRecorded', 'PriceChanged', 'SoldOutChanged', 'ProductMenuChanged', 'ItemsTransferred', 'PaymentCancelled', 'PaymentCorrected')");
                    table.ForeignKey(
                        name: "fk_audit_logs_staff_staff_id",
                        column: x => x.staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "payments",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    bill_id = table.Column<int>(type: "integer", nullable: false),
                    method = table.Column<string>(type: "text", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    recorded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    recorded_by_staff_id = table.Column<int>(type: "integer", nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    corrected_from_payment_id = table.Column<int>(type: "integer", nullable: true),
                    cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelled_by_staff_id = table.Column<int>(type: "integer", nullable: true),
                    cancel_approved_by_staff_id = table.Column<int>(type: "integer", nullable: true),
                    cancel_reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_payments", x => x.id);
                    table.CheckConstraint("ck_payments_amount_positive", "amount > 0");
                    table.CheckConstraint("ck_payments_cancel_fields", "(cancelled_at IS NULL) = (cancelled_by_staff_id IS NULL) AND (cancelled_at IS NULL) = (cancel_approved_by_staff_id IS NULL) AND (cancelled_at IS NULL) = (cancel_reason IS NULL)");
                    table.CheckConstraint("ck_payments_corrected_from_not_self", "corrected_from_payment_id <> id");
                    table.CheckConstraint("ck_payments_method", "method IN ('Cash', 'Card')");
                    table.ForeignKey(
                        name: "fk_payments_bills_bill_id",
                        column: x => x.bill_id,
                        principalTable: "bills",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_payments_payments_corrected_from_payment_id",
                        column: x => x.corrected_from_payment_id,
                        principalTable: "payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_payments_staff_cancel_approved_by_staff_id",
                        column: x => x.cancel_approved_by_staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_payments_staff_cancelled_by_staff_id",
                        column: x => x.cancelled_by_staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_payments_staff_recorded_by_staff_id",
                        column: x => x.recorded_by_staff_id,
                        principalTable: "staff",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "print_jobs",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    order_id = table.Column<int>(type: "integer", nullable: true),
                    type = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    payload = table.Column<JsonDocument>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    printed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    last_error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_print_jobs", x => x.id);
                    table.CheckConstraint("ck_print_jobs_attempts_non_negative", "attempts >= 0");
                    table.CheckConstraint("ck_print_jobs_status", "status IN ('Pending', 'Printed', 'Failed')");
                    table.CheckConstraint("ck_print_jobs_status_printed_at", "(status = 'Printed') = (printed_at IS NOT NULL)");
                    table.CheckConstraint("ck_print_jobs_type", "type IN ('New', 'Update', 'Cancel', 'Transfer')");
                    table.CheckConstraint("ck_print_jobs_type_order_id", "(type = 'Transfer') = (order_id IS NULL)");
                    table.ForeignKey(
                        name: "fk_print_jobs_orders_order_id",
                        column: x => x.order_id,
                        principalTable: "orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "payment_items",
                columns: table => new
                {
                    payment_id = table.Column<int>(type: "integer", nullable: false),
                    order_item_id = table.Column<int>(type: "integer", nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_payment_items", x => new { x.payment_id, x.order_item_id });
                    table.CheckConstraint("ck_payment_items_quantity_positive", "quantity > 0");
                    table.ForeignKey(
                        name: "fk_payment_items_order_items_order_item_id",
                        column: x => x.order_item_id,
                        principalTable: "order_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_payment_items_payments_payment_id",
                        column: x => x.payment_id,
                        principalTable: "payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_entity_type_entity_id",
                table: "audit_logs",
                columns: new[] { "entity_type", "entity_id" });

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_staff_id",
                table: "audit_logs",
                column: "staff_id");

            migrationBuilder.CreateIndex(
                name: "ix_payment_items_order_item_id",
                table: "payment_items",
                column: "order_item_id");

            migrationBuilder.CreateIndex(
                name: "ix_payments_bill_id",
                table: "payments",
                column: "bill_id");

            migrationBuilder.CreateIndex(
                name: "ix_payments_cancel_approved_by_staff_id",
                table: "payments",
                column: "cancel_approved_by_staff_id");

            migrationBuilder.CreateIndex(
                name: "ix_payments_cancelled_by_staff_id",
                table: "payments",
                column: "cancelled_by_staff_id");

            migrationBuilder.CreateIndex(
                name: "ix_payments_corrected_from_payment_id",
                table: "payments",
                column: "corrected_from_payment_id");

            migrationBuilder.CreateIndex(
                name: "ix_payments_recorded_at",
                table: "payments",
                column: "recorded_at");

            migrationBuilder.CreateIndex(
                name: "ix_payments_recorded_by_staff_id",
                table: "payments",
                column: "recorded_by_staff_id");

            migrationBuilder.CreateIndex(
                name: "ux_payments_idempotency_key",
                table: "payments",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_print_jobs_order_id",
                table: "print_jobs",
                column: "order_id");

            migrationBuilder.CreateIndex(
                name: "ix_print_jobs_status",
                table: "print_jobs",
                column: "status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_logs");

            migrationBuilder.DropTable(
                name: "payment_items");

            migrationBuilder.DropTable(
                name: "print_jobs");

            migrationBuilder.DropTable(
                name: "payments");
        }
    }
}
