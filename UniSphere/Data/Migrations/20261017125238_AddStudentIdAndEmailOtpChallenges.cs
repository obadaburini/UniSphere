using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UniSphere.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentIdAndEmailOtpChallenges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "StudentId",
                table: "AspNetUsers",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EmailOtpChallenges",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Purpose = table.Column<int>(type: "int", nullable: false),
                    CodeHash = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UsedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FailedAttemptCount = table.Column<int>(type: "int", nullable: false),
                    ResetGrantHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ResetGrantExpiresAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmailOtpChallenges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EmailOtpChallenges_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Backfill only unambiguous numeric legacy student identities. Never rewrite email,
            // username, roles or staff records; colliding/unknown IDs remain nullable for review.
            migrationBuilder.Sql("""
                ;WITH Candidates AS (
                    SELECT u.Id, LEFT(u.Email, NULLIF(CHARINDEX('@', u.Email), 0) - 1) AS StudentNumber
                    FROM AspNetUsers u
                    WHERE CHARINDEX('@', u.Email) BETWEEN 2 AND 65
                      AND SUBSTRING(u.Email, CHARINDEX('@', u.Email), 256) IN ('@zu.edu.jo', '@edu.zu.jo')
                      AND LEFT(u.Email, NULLIF(CHARINDEX('@', u.Email), 0) - 1) COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^0-9]%'
                      AND EXISTS (SELECT 1 FROM AspNetUserRoles ur JOIN AspNetRoles r ON r.Id = ur.RoleId WHERE ur.UserId = u.Id AND r.Name = 'Student')
                      AND NOT EXISTS (SELECT 1 FROM AspNetUserRoles ur JOIN AspNetRoles r ON r.Id = ur.RoleId WHERE ur.UserId = u.Id AND r.Name IN ('Admin','SuperAdmin','Driver','CampusAdmin','LostFoundAdmin'))
                ), UniqueCandidates AS (
                    SELECT Id, StudentNumber, COUNT(*) OVER (PARTITION BY StudentNumber) AS Matches FROM Candidates
                )
                UPDATE u SET StudentId = c.StudentNumber
                FROM AspNetUsers u JOIN UniqueCandidates c ON u.Id = c.Id
                WHERE c.Matches = 1 AND u.StudentId IS NULL;
                """);
            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_StudentId",
                table: "AspNetUsers",
                column: "StudentId",
                unique: true,
                filter: "[StudentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EmailOtpChallenges_UserId_Purpose",
                table: "EmailOtpChallenges",
                columns: new[] { "UserId", "Purpose" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EmailOtpChallenges");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_StudentId",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "StudentId",
                table: "AspNetUsers");
        }
    }
}
