using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniSphere.Data.Migrations
{
    /// <inheritdoc />
    public partial class SavedBusLocationsAndIssueReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "BusIssues",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReviewStartedAt",
                table: "BusIssues",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SubmissionId",
                table: "BusIssues",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LocationUpdatedAt",
                table: "Buses",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_BusIssues_SubmissionId",
                table: "BusIssues",
                column: "SubmissionId",
                unique: true,
                filter: "[SubmissionId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BusIssues_SubmissionId",
                table: "BusIssues");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "BusIssues");

            migrationBuilder.DropColumn(
                name: "ReviewStartedAt",
                table: "BusIssues");

            migrationBuilder.DropColumn(
                name: "SubmissionId",
                table: "BusIssues");

            migrationBuilder.DropColumn(
                name: "LocationUpdatedAt",
                table: "Buses");
        }
    }
}
