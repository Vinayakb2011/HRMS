using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HotelRental.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TenantsAndAgreements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tenants",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    tenant_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    legal_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    display_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    contact_person_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    billing_address_line1 = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    billing_address_line2 = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    state = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    state_code = table.Column<string>(type: "character(2)", fixedLength: true, maxLength: 2, nullable: false),
                    country = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    postal_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    primary_phone = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    alternate_phone = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: true),
                    primary_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    cc_email_addresses = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    gst_number = table.Column<string>(type: "character(15)", fixedLength: true, maxLength: 15, nullable: true),
                    pan_number = table.Column<string>(type: "character(10)", fixedLength: true, maxLength: 10, nullable: true),
                    tax_registration_status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    is_igst_applicable = table.Column<bool>(type: "boolean", nullable: false),
                    tds_applicable = table.Column<bool>(type: "boolean", nullable: false),
                    default_tds_rate = table.Column<decimal>(type: "numeric(7,4)", nullable: true),
                    existing_tenant_before_system = table.Column<bool>(type: "boolean", nullable: false),
                    original_rental_start_date = table.Column<DateOnly>(type: "date", nullable: true),
                    migration_remarks = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tenants", x => x.id);
                    table.CheckConstraint("ck_tenants_tds_rate", "default_tds_rate IS NULL OR default_tds_rate BETWEEN 0 AND 100");
                });

            migrationBuilder.CreateTable(
                name: "rental_agreements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    hotel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    agreement_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    rental_location_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    shop_or_unit_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    floor = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    usage_description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    area_in_square_feet = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    agreement_start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    agreement_end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    billing_start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    lock_in_period_months = table.Column<int>(type: "integer", nullable: false),
                    notice_period_months = table.Column<int>(type: "integer", nullable: false),
                    security_deposit_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    advance_payment_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    monthly_rent_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    payment_due_day = table.Column<int>(type: "integer", nullable: true),
                    interest_applicable = table.Column<bool>(type: "boolean", nullable: false),
                    interest_rate = table.Column<decimal>(type: "numeric(7,4)", nullable: true),
                    rent_escalation_applicable = table.Column<bool>(type: "boolean", nullable: false),
                    escalation_percentage = table.Column<decimal>(type: "numeric(7,4)", nullable: true),
                    escalation_frequency_months = table.Column<int>(type: "integer", nullable: true),
                    next_escalation_date = table.Column<DateOnly>(type: "date", nullable: true),
                    is_auto_invoice_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    is_unit_exclusive = table.Column<bool>(type: "boolean", nullable: false),
                    termination_date = table.Column<DateOnly>(type: "date", nullable: true),
                    termination_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    remarks = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    agreement_document_path = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    overlap_override_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    renewed_from_agreement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_rental_agreements", x => x.id);
                    table.CheckConstraint("ck_rental_agreements_amounts", "monthly_rent_amount >= 0 AND security_deposit_amount >= 0 AND advance_payment_amount >= 0 AND area_in_square_feet >= 0");
                    table.CheckConstraint("ck_rental_agreements_dates", "(agreement_end_date IS NULL OR agreement_end_date >= agreement_start_date) AND billing_start_date >= agreement_start_date");
                    table.CheckConstraint("ck_rental_agreements_payment_due_day", "payment_due_day IS NULL OR payment_due_day BETWEEN 1 AND 28");
                    table.ForeignKey(
                        name: "fk_rental_agreements_hotels_hotel_id",
                        column: x => x.hotel_id,
                        principalTable: "hotels",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_rental_agreements_rental_agreements_renewed_from_agreement_",
                        column: x => x.renewed_from_agreement_id,
                        principalTable: "rental_agreements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_rental_agreements_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "opening_balances",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    hotel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rental_agreement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    as_of_date = table.Column<DateOnly>(type: "date", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    remarks = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_opening_balances", x => x.id);
                    table.ForeignKey(
                        name: "fk_opening_balances_hotels_hotel_id",
                        column: x => x.hotel_id,
                        principalTable: "hotels",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_opening_balances_rental_agreements_rental_agreement_id",
                        column: x => x.rental_agreement_id,
                        principalTable: "rental_agreements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_opening_balances_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_opening_balances_hotel_id",
                table: "opening_balances",
                column: "hotel_id");

            migrationBuilder.CreateIndex(
                name: "ix_opening_balances_rental_agreement_id",
                table: "opening_balances",
                column: "rental_agreement_id");

            migrationBuilder.CreateIndex(
                name: "ix_opening_balances_tenant_id",
                table: "opening_balances",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_rental_agreements_agreement_number",
                table: "rental_agreements",
                column: "agreement_number",
                unique: true,
                filter: "NOT is_deleted");

            migrationBuilder.CreateIndex(
                name: "ix_rental_agreements_hotel_id_shop_or_unit_number",
                table: "rental_agreements",
                columns: new[] { "hotel_id", "shop_or_unit_number" });

            migrationBuilder.CreateIndex(
                name: "ix_rental_agreements_renewed_from_agreement_id",
                table: "rental_agreements",
                column: "renewed_from_agreement_id");

            migrationBuilder.CreateIndex(
                name: "ix_rental_agreements_tenant_id",
                table: "rental_agreements",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "ix_tenants_display_name",
                table: "tenants",
                column: "display_name");

            migrationBuilder.CreateIndex(
                name: "ix_tenants_tenant_code",
                table: "tenants",
                column: "tenant_code",
                unique: true,
                filter: "NOT is_deleted");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "opening_balances");

            migrationBuilder.DropTable(
                name: "rental_agreements");

            migrationBuilder.DropTable(
                name: "tenants");
        }
    }
}
