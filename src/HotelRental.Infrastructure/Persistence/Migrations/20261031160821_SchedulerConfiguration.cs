using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HotelRental.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SchedulerConfiguration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "scheduler_configurations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    job_name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    display_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    schedule_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    day_of_month = table.Column<int>(type: "integer", nullable: true),
                    time_of_day = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    interval_minutes = table.Column<int>(type: "integer", nullable: true),
                    time_zone_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    last_run_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    next_run_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    last_message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scheduler_configurations", x => x.id);
                    table.CheckConstraint("ck_scheduler_configurations_day", "day_of_month IS NULL OR day_of_month BETWEEN 1 AND 31");
                    table.CheckConstraint("ck_scheduler_configurations_interval", "interval_minutes IS NULL OR interval_minutes BETWEEN 1 AND 1440");
                });

            migrationBuilder.CreateTable(
                name: "scheduler_heartbeats",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    instance_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    machine_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_beat_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scheduler_heartbeats", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_scheduler_configurations_job_name",
                table: "scheduler_configurations",
                column: "job_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_scheduler_heartbeats_instance_name",
                table: "scheduler_heartbeats",
                column: "instance_name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "scheduler_configurations");

            migrationBuilder.DropTable(
                name: "scheduler_heartbeats");
        }
    }
}
