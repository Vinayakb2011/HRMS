using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HotelRental.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HotelMasters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "documents",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    original_file_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    storage_key = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    related_entity_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    related_entity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_documents", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "hotels",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    hotel_code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    legal_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    display_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    address_line1 = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    address_line2 = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    landmark = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    city = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    district = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    state = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    state_code = table.Column<string>(type: "character(2)", fixedLength: true, maxLength: 2, nullable: false),
                    country = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    postal_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    phone_number = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    alternate_phone_number = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: true),
                    email_address = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    website = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    gst_number = table.Column<string>(type: "character(15)", fixedLength: true, maxLength: 15, nullable: false),
                    pan_number = table.Column<string>(type: "character(10)", fixedLength: true, maxLength: 10, nullable: false),
                    cin_number = table.Column<string>(type: "character varying(21)", maxLength: 21, nullable: true),
                    logo_path = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    authorized_signatory_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    signature_image_path = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    default_currency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    default_time_zone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    financial_year_start_month = table.Column<int>(type: "integer", nullable: false),
                    default_payment_due_day = table.Column<int>(type: "integer", nullable: false),
                    default_cgst_rate = table.Column<decimal>(type: "numeric(7,4)", nullable: false),
                    default_sgst_rate = table.Column<decimal>(type: "numeric(7,4)", nullable: false),
                    default_igst_rate = table.Column<decimal>(type: "numeric(7,4)", nullable: false),
                    is_upi_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    invoice_terms = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    payment_instructions = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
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
                    table.PrimaryKey("pk_hotels", x => x.id);
                    table.CheckConstraint("ck_hotels_default_payment_due_day", "default_payment_due_day BETWEEN 1 AND 28");
                    table.CheckConstraint("ck_hotels_financial_year_start_month", "financial_year_start_month BETWEEN 1 AND 12");
                    table.CheckConstraint("ck_hotels_tax_rates", "default_cgst_rate BETWEEN 0 AND 100 AND default_sgst_rate BETWEEN 0 AND 100 AND default_igst_rate BETWEEN 0 AND 100");
                });

            migrationBuilder.CreateTable(
                name: "hotel_bank_accounts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    hotel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_display_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    account_holder_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    bank_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    branch_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    account_number = table.Column<string>(type: "character varying(18)", maxLength: 18, nullable: false),
                    ifsc_code = table.Column<string>(type: "character(11)", fixedLength: true, maxLength: 11, nullable: false),
                    account_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    upi_id = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    payment_payee_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    is_default_for_invoice = table.Column<bool>(type: "boolean", nullable: false),
                    include_bank_details_on_invoice = table.Column<bool>(type: "boolean", nullable: false),
                    include_upi_qr_code_on_invoice = table.Column<bool>(type: "boolean", nullable: false),
                    effective_from = table.Column<DateOnly>(type: "date", nullable: false),
                    effective_to = table.Column<DateOnly>(type: "date", nullable: true),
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
                    table.PrimaryKey("pk_hotel_bank_accounts", x => x.id);
                    table.CheckConstraint("ck_hotel_bank_accounts_effective_dates", "effective_to IS NULL OR effective_to >= effective_from");
                    table.ForeignKey(
                        name: "fk_hotel_bank_accounts_hotels_hotel_id",
                        column: x => x.hotel_id,
                        principalTable: "hotels",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_documents_related_entity_type_related_entity_id",
                table: "documents",
                columns: new[] { "related_entity_type", "related_entity_id" });

            migrationBuilder.CreateIndex(
                name: "ix_documents_storage_key",
                table: "documents",
                column: "storage_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_hotel_bank_accounts_hotel_id",
                table: "hotel_bank_accounts",
                column: "hotel_id",
                unique: true,
                filter: "is_default_for_invoice AND is_active AND NOT is_deleted");

            migrationBuilder.CreateIndex(
                name: "ix_hotels_hotel_code",
                table: "hotels",
                column: "hotel_code",
                unique: true,
                filter: "NOT is_deleted");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "documents");

            migrationBuilder.DropTable(
                name: "hotel_bank_accounts");

            migrationBuilder.DropTable(
                name: "hotels");
        }
    }
}
