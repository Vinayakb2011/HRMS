using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HotelRental.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ElectricityAndSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "application_settings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    value = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_application_settings", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "electricity_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    hotel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rental_agreement_id = table.Column<Guid>(type: "uuid", nullable: false),
                    charge_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    billing_year = table.Column<int>(type: "integer", nullable: false),
                    billing_month = table.Column<int>(type: "integer", nullable: false),
                    previous_meter_reading = table.Column<decimal>(type: "numeric(14,3)", nullable: true),
                    current_meter_reading = table.Column<decimal>(type: "numeric(14,3)", nullable: true),
                    units_consumed = table.Column<decimal>(type: "numeric(14,3)", nullable: true),
                    rate_per_unit = table.Column<decimal>(type: "numeric(12,4)", nullable: true),
                    fixed_charge = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    manual_taxable_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    source_bill_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    source_bill_date = table.Column<DateOnly>(type: "date", nullable: true),
                    source_document_path = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    entry_status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    remarks = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    skip_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    entered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    entered_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    approved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    approved_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    invoice_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_electricity_entries", x => x.id);
                    table.CheckConstraint("ck_electricity_entries_amounts", "manual_taxable_amount >= 0 AND (units_consumed IS NULL OR units_consumed >= 0) AND (rate_per_unit IS NULL OR rate_per_unit >= 0)");
                    table.CheckConstraint("ck_electricity_entries_month", "billing_month BETWEEN 1 AND 12");
                    table.CheckConstraint("ck_electricity_entries_readings", "previous_meter_reading IS NULL OR current_meter_reading IS NULL OR current_meter_reading >= previous_meter_reading");
                    table.ForeignKey(
                        name: "fk_electricity_entries_charge_types_charge_type_id",
                        column: x => x.charge_type_id,
                        principalTable: "charge_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_electricity_entries_hotels_hotel_id",
                        column: x => x.hotel_id,
                        principalTable: "hotels",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_electricity_entries_rental_agreements_rental_agreement_id",
                        column: x => x.rental_agreement_id,
                        principalTable: "rental_agreements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_electricity_entries_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_application_settings_key",
                table: "application_settings",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_electricity_entries_charge_type_id",
                table: "electricity_entries",
                column: "charge_type_id");

            migrationBuilder.CreateIndex(
                name: "ix_electricity_entries_hotel_id_billing_year_billing_month",
                table: "electricity_entries",
                columns: new[] { "hotel_id", "billing_year", "billing_month" });

            migrationBuilder.CreateIndex(
                name: "ix_electricity_entries_rental_agreement_id_charge_type_id_bill",
                table: "electricity_entries",
                columns: new[] { "rental_agreement_id", "charge_type_id", "billing_year", "billing_month" },
                unique: true,
                filter: "entry_status <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "ix_electricity_entries_tenant_id",
                table: "electricity_entries",
                column: "tenant_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "application_settings");

            migrationBuilder.DropTable(
                name: "electricity_entries");
        }
    }
}
