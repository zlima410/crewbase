using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FlooringManager.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddJobScheduling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "UpdatedAt",
                table: "jobs",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "TimeZoneId",
                table: "companies",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_jobs_CompanyId_ScheduledStart",
                table: "jobs",
                columns: new[] { "CompanyId", "ScheduledStart" });

            // Existing jobs have never been edited, so their last update is their creation.
            migrationBuilder.Sql(@"UPDATE jobs SET ""UpdatedAt"" = ""CreatedAt"";");

            // Existing companies are deliberately left with an empty TimeZoneId rather
            // than a guessed default (ADR-012): scheduling fails loudly until each one is
            // set, e.g. UPDATE companies SET "TimeZoneId" = 'America/New_York' WHERE ...;
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_jobs_CompanyId_ScheduledStart",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "TimeZoneId",
                table: "companies");
        }
    }
}
