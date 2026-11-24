using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zaliczenie.ApiService.Migrations
{
    /// <inheritdoc />
    public partial class AddReportClientId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "client_report_id",
                table: "reports",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "ix_reports_reporter_id_client_report_id",
                table: "reports",
                columns: new[] { "reporter_id", "client_report_id" },
                unique: true,
                filter: "client_report_id IS NOT NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_reports_reporter_id_client_report_id",
                table: "reports"
            );

            migrationBuilder.DropColumn(name: "client_report_id", table: "reports");
        }
    }
}
