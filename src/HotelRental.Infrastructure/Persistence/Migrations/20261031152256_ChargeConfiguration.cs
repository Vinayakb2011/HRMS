using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HotelRental.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ChargeConfiguration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "charge_types",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    calculation_method = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    invoice_mode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    invoice_category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    tax_applicable = table.Column<bool>(type: "boolean", nullable: false),
                    default_cgst_rate = table.Column<decimal>(type: "numeric(7,4)", nullable: false),
                    default_sgst_rate = table.Column<decimal>(type: "numeric(7,4)", nullable: false),
                    default_igst_rate = table.Column<decimal>(type: "numeric(7,4)", nullable: false),
                    sac_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    requires_monthly_manual_entry = table.Column<bool>(type: "boolean", nullable: false),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("pk_charge_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "tenant_charge_configurations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    rental_agreement_id = table.Column<Guid>(type: "uuid", nullable: false),
                    charge_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    billing_frequency = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    fixed_amount = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    rate_per_square_foot = table.Column<decimal>(type: "numeric(12,4)", nullable: true),
                    area_in_square_feet = table.Column<decimal>(type: "numeric(12,2)", nullable: true),
                    minimum_charge = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                    tax_applicable = table.Column<bool>(type: "boolean", nullable: false),
                    cgst_rate = table.Column<decimal>(type: "numeric(7,4)", nullable: false),
                    sgst_rate = table.Column<decimal>(type: "numeric(7,4)", nullable: false),
                    igst_rate = table.Column<decimal>(type: "numeric(7,4)", nullable: false),
                    invoice_mode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    effective_from = table.Column<DateOnly>(type: "date", nullable: false),
                    effective_to = table.Column<DateOnly>(type: "date", nullable: true),
                    is_auto_bill_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    line_description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("pk_tenant_charge_configurations", x => x.id);
                    table.CheckConstraint("ck_tenant_charge_configurations_amounts", "(fixed_amount IS NULL OR fixed_amount >= 0) AND (rate_per_square_foot IS NULL OR rate_per_square_foot >= 0) AND (minimum_charge IS NULL OR minimum_charge >= 0)");
                    table.CheckConstraint("ck_tenant_charge_configurations_dates", "effective_to IS NULL OR effective_to >= effective_from");
                    table.CheckConstraint("ck_tenant_charge_configurations_tax_rates", "cgst_rate BETWEEN 0 AND 100 AND sgst_rate BETWEEN 0 AND 100 AND igst_rate BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "fk_tenant_charge_configurations_charge_types_charge_type_id",
                        column: x => x.charge_type_id,
                        principalTable: "charge_types",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_tenant_charge_configurations_rental_agreements_rental_agree",
                        column: x => x.rental_agreement_id,
                        principalTable: "rental_agreements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_charge_types_code",
                table: "charge_types",
                column: "code",
                unique: true,
                filter: "NOT is_deleted");

            migrationBuilder.CreateIndex(
                name: "ix_tenant_charge_configurations_charge_type_id",
                table: "tenant_charge_configurations",
                column: "charge_type_id");

            migrationBuilder.CreateIndex(
                name: "ix_tenant_charge_configurations_rental_agreement_id_charge_typ",
                table: "tenant_charge_configurations",
                columns: new[] { "rental_agreement_id", "charge_type_id", "effective_from" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tenant_charge_configurations");

            migrationBuilder.DropTable(
                name: "charge_types");
        }
    }
}
