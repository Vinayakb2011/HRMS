using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HotelRental.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InvoicesAndExecutions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameIndex(
                name: "ix_hotel_bank_accounts_hotel_id",
                table: "hotel_bank_accounts",
                newName: "ux_hotel_bank_accounts_single_default");

            migrationBuilder.RenameIndex(
                name: "ix_electricity_entries_rental_agreement_id_charge_type_id_bill",
                table: "electricity_entries",
                newName: "ux_electricity_entries_month");

            migrationBuilder.CreateTable(
                name: "invoice_sequences",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    hotel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    prefix = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    financial_year = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    next_number = table.Column<long>(type: "bigint", nullable: false),
                    padding_length = table.Column<int>(type: "integer", nullable: false),
                    separator = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_invoice_sequences", x => x.id);
                    table.CheckConstraint("ck_invoice_sequences_next_number", "next_number >= 1");
                    table.CheckConstraint("ck_invoice_sequences_padding", "padding_length BETWEEN 1 AND 12");
                    table.ForeignKey(
                        name: "fk_invoice_sequences_hotels_hotel_id",
                        column: x => x.hotel_id,
                        principalTable: "hotels",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "scheduler_executions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    job_name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    scheduled_fire_time = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    actual_start_time = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completion_time = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    billing_year = table.Column<int>(type: "integer", nullable: true),
                    billing_month = table.Column<int>(type: "integer", nullable: true),
                    hotel_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    total_tenants = table.Column<int>(type: "integer", nullable: false),
                    successful_tenants = table.Column<int>(type: "integer", nullable: false),
                    failed_tenants = table.Column<int>(type: "integer", nullable: false),
                    skipped_tenants = table.Column<int>(type: "integer", nullable: false),
                    total_invoices = table.Column<int>(type: "integer", nullable: false),
                    total_emails = table.Column<int>(type: "integer", nullable: false),
                    error_summary = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    triggered_by = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    triggered_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    triggered_by_user_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    lock_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scheduler_executions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "invoices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    hotel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rental_agreement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    invoice_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    invoice_category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    charge_type_id = table.Column<Guid>(type: "uuid", nullable: true),
                    billing_unit_key = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    financial_year = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    billing_year = table.Column<int>(type: "integer", nullable: false),
                    billing_month = table.Column<int>(type: "integer", nullable: false),
                    billing_period_start = table.Column<DateOnly>(type: "date", nullable: false),
                    billing_period_end = table.Column<DateOnly>(type: "date", nullable: false),
                    invoice_date = table.Column<DateOnly>(type: "date", nullable: false),
                    due_date = table.Column<DateOnly>(type: "date", nullable: false),
                    currency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    place_of_supply = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    tenant_gst_number_snapshot = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: true),
                    tenant_pan_number_snapshot = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    hotel_gst_number_snapshot = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    hotel_pan_number_snapshot = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    tax_mode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    taxable_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    cgst_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    sgst_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    igst_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    rounding_adjustment = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    total_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    amount_paid = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    credits_applied = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    balance_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    amount_in_words = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    invoice_status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    pdf_file_path = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    pdf_checksum = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    pdf_generated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    scheduler_execution_id = table.Column<Guid>(type: "uuid", nullable: true),
                    approved_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    approved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelled_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    cancellation_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    replaces_invoice_id = table.Column<Guid>(type: "uuid", nullable: true),
                    replaced_by_invoice_id = table.Column<Guid>(type: "uuid", nullable: true),
                    original_invoice_id = table.Column<Guid>(type: "uuid", nullable: true),
                    snapshot_json = table.Column<string>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_invoices", x => x.id);
                    table.CheckConstraint("ck_invoices_amounts", "taxable_amount >= 0 AND cgst_amount >= 0 AND sgst_amount >= 0 AND igst_amount >= 0 AND total_amount >= 0 AND amount_paid >= 0 AND credits_applied >= 0 AND balance_amount >= 0");
                    table.CheckConstraint("ck_invoices_month", "billing_month BETWEEN 1 AND 12");
                    table.CheckConstraint("ck_invoices_period", "billing_period_end >= billing_period_start");
                    table.CheckConstraint("ck_invoices_tax_exclusive", "igst_amount = 0 OR (cgst_amount = 0 AND sgst_amount = 0)");
                    table.ForeignKey(
                        name: "fk_invoices_charge_types_charge_type_id",
                        column: x => x.charge_type_id,
                        principalTable: "charge_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_invoices_hotels_hotel_id",
                        column: x => x.hotel_id,
                        principalTable: "hotels",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_invoices_invoices_original_invoice_id",
                        column: x => x.original_invoice_id,
                        principalTable: "invoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_invoices_rental_agreements_rental_agreement_id",
                        column: x => x.rental_agreement_id,
                        principalTable: "rental_agreements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_invoices_scheduler_executions_scheduler_execution_id",
                        column: x => x.scheduler_execution_id,
                        principalTable: "scheduler_executions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_invoices_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "scheduler_execution_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    scheduler_execution_id = table.Column<Guid>(type: "uuid", nullable: false),
                    hotel_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tenant_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    rental_agreement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    agreement_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    charge_description = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: true),
                    invoice_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    message = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scheduler_execution_items", x => x.id);
                    table.ForeignKey(
                        name: "fk_scheduler_execution_items_scheduler_executions_scheduler_ex",
                        column: x => x.scheduler_execution_id,
                        principalTable: "scheduler_executions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "invoice_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    charge_type_id = table.Column<Guid>(type: "uuid", nullable: true),
                    description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    sac_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    quantity = table.Column<decimal>(type: "numeric(14,3)", nullable: false),
                    unit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    rate = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    taxable_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    cgst_rate = table.Column<decimal>(type: "numeric(7,4)", nullable: false),
                    cgst_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    sgst_rate = table.Column<decimal>(type: "numeric(7,4)", nullable: false),
                    sgst_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    igst_rate = table.Column<decimal>(type: "numeric(7,4)", nullable: false),
                    igst_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    total_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    electricity_entry_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_invoice_lines", x => x.id);
                    table.CheckConstraint("ck_invoice_lines_tax_exclusive", "igst_amount = 0 OR (cgst_amount = 0 AND sgst_amount = 0)");
                    table.ForeignKey(
                        name: "fk_invoice_lines_charge_types_charge_type_id",
                        column: x => x.charge_type_id,
                        principalTable: "charge_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_invoice_lines_invoices_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "invoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "invoice_payments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payment_date = table.Column<DateOnly>(type: "date", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    payment_mode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_invoice_payments", x => x.id);
                    table.CheckConstraint("ck_invoice_payments_amount", "amount > 0");
                    table.ForeignKey(
                        name: "fk_invoice_payments_invoices_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "invoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_invoice_lines_charge_type_id",
                table: "invoice_lines",
                column: "charge_type_id");

            migrationBuilder.CreateIndex(
                name: "ix_invoice_lines_invoice_id",
                table: "invoice_lines",
                column: "invoice_id");

            migrationBuilder.CreateIndex(
                name: "ix_invoice_payments_invoice_id",
                table: "invoice_payments",
                column: "invoice_id");

            migrationBuilder.CreateIndex(
                name: "ix_invoice_sequences_hotel_id_invoice_category_financial_year",
                table: "invoice_sequences",
                columns: new[] { "hotel_id", "invoice_category", "financial_year" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_invoices_billing_year_billing_month_hotel_id",
                table: "invoices",
                columns: new[] { "billing_year", "billing_month", "hotel_id" });

            migrationBuilder.CreateIndex(
                name: "ix_invoices_charge_type_id",
                table: "invoices",
                column: "charge_type_id");

            migrationBuilder.CreateIndex(
                name: "ix_invoices_hotel_id_invoice_number",
                table: "invoices",
                columns: new[] { "hotel_id", "invoice_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_invoices_invoice_status",
                table: "invoices",
                column: "invoice_status");

            migrationBuilder.CreateIndex(
                name: "ix_invoices_original_invoice_id",
                table: "invoices",
                column: "original_invoice_id");

            migrationBuilder.CreateIndex(
                name: "ix_invoices_scheduler_execution_id",
                table: "invoices",
                column: "scheduler_execution_id");

            migrationBuilder.CreateIndex(
                name: "ix_invoices_tenant_id_invoice_date",
                table: "invoices",
                columns: new[] { "tenant_id", "invoice_date" });

            migrationBuilder.CreateIndex(
                name: "ux_invoices_billing_unit_month",
                table: "invoices",
                columns: new[] { "rental_agreement_id", "billing_unit_key", "billing_year", "billing_month" },
                unique: true,
                filter: "invoice_status NOT IN ('Cancelled', 'Replaced') AND invoice_category NOT IN ('CreditNote', 'DebitNote')");

            migrationBuilder.CreateIndex(
                name: "ix_scheduler_execution_items_scheduler_execution_id_status",
                table: "scheduler_execution_items",
                columns: new[] { "scheduler_execution_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_scheduler_executions_billing_year_billing_month",
                table: "scheduler_executions",
                columns: new[] { "billing_year", "billing_month" });

            migrationBuilder.CreateIndex(
                name: "ix_scheduler_executions_job_name_actual_start_time",
                table: "scheduler_executions",
                columns: new[] { "job_name", "actual_start_time" });

            migrationBuilder.CreateIndex(
                name: "ix_scheduler_executions_lock_key",
                table: "scheduler_executions",
                column: "lock_key",
                unique: true,
                filter: "lock_key IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "invoice_lines");

            migrationBuilder.DropTable(
                name: "invoice_payments");

            migrationBuilder.DropTable(
                name: "invoice_sequences");

            migrationBuilder.DropTable(
                name: "scheduler_execution_items");

            migrationBuilder.DropTable(
                name: "invoices");

            migrationBuilder.DropTable(
                name: "scheduler_executions");

            migrationBuilder.RenameIndex(
                name: "ux_hotel_bank_accounts_single_default",
                table: "hotel_bank_accounts",
                newName: "ix_hotel_bank_accounts_hotel_id");

            migrationBuilder.RenameIndex(
                name: "ux_electricity_entries_month",
                table: "electricity_entries",
                newName: "ix_electricity_entries_rental_agreement_id_charge_type_id_bill");
        }
    }
}
