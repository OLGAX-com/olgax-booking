using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OlgaxBook.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class _003_AddOnlinePaymentCheckout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_payments_method",
                table: "payments");

            migrationBuilder.CreateTable(
                name: "payment_checkout_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    business_id = table.Column<Guid>(type: "uuid", nullable: false),
                    appointment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    provider_session_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    payment_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "char(3)", fixedLength: true, maxLength: 3, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    checkout_url = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    session_token_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_payment_checkout_sessions", x => x.id);
                    table.CheckConstraint("ck_payment_checkout_sessions_amount_positive", "amount > 0");
                    table.CheckConstraint("ck_payment_checkout_sessions_currency_format", "currency ~ '^[A-Z]{3}$'");
                    table.CheckConstraint("ck_payment_checkout_sessions_status", "status IN ('open', 'completed', 'failed', 'expired', 'cancelled')");
                    table.CheckConstraint("ck_payment_checkout_sessions_type", "payment_type IN ('full', 'deposit', 'balance')");
                    table.ForeignKey(
                        name: "fk_payment_checkout_sessions_appointment",
                        columns: x => new { x.business_id, x.appointment_id },
                        principalTable: "appointments",
                        principalColumns: new[] { "business_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_payment_checkout_sessions_business_id",
                        column: x => x.business_id,
                        principalTable: "businesses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_payment_checkout_sessions_payment",
                        columns: x => new { x.business_id, x.payment_id },
                        principalTable: "payments",
                        principalColumns: new[] { "business_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "webhook_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    business_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payment_id = table.Column<Guid>(type: "uuid", nullable: true),
                    provider = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    provider_event_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    event_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    processing_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    failure_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_webhook_events", x => x.id);
                    table.CheckConstraint("ck_webhook_events_processing_status", "processing_status IN ('pending', 'processed', 'ignored', 'failed')");
                    table.ForeignKey(
                        name: "fk_webhook_events_business_id",
                        column: x => x.business_id,
                        principalTable: "businesses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_webhook_events_payment_id",
                        column: x => x.payment_id,
                        principalTable: "payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_payments_method",
                table: "payments",
                sql: "payment_method IN ('cash', 'card_terminal', 'bank_transfer', 'online_gateway')");

            migrationBuilder.CreateIndex(
                name: "ix_payment_checkout_sessions_business_appointment_status",
                table: "payment_checkout_sessions",
                columns: new[] { "business_id", "appointment_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_payment_checkout_sessions_business_id_payment_id",
                table: "payment_checkout_sessions",
                columns: new[] { "business_id", "payment_id" });

            migrationBuilder.CreateIndex(
                name: "uq_payment_checkout_sessions_idempotency_key",
                table: "payment_checkout_sessions",
                columns: new[] { "business_id", "appointment_id", "idempotency_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_payment_checkout_sessions_provider_session_id",
                table: "payment_checkout_sessions",
                columns: new[] { "provider", "provider_session_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_webhook_events_business_received_at",
                table: "webhook_events",
                columns: new[] { "business_id", "received_at" });

            migrationBuilder.CreateIndex(
                name: "ix_webhook_events_payment_id",
                table: "webhook_events",
                column: "payment_id");

            migrationBuilder.CreateIndex(
                name: "uq_webhook_events_provider_event_id",
                table: "webhook_events",
                columns: new[] { "provider", "provider_event_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "payment_checkout_sessions");

            migrationBuilder.DropTable(
                name: "webhook_events");

            migrationBuilder.DropCheckConstraint(
                name: "ck_payments_method",
                table: "payments");

            migrationBuilder.AddCheckConstraint(
                name: "ck_payments_method",
                table: "payments",
                sql: "payment_method IN ('cash', 'card_terminal', 'bank_transfer')");
        }
    }
}
