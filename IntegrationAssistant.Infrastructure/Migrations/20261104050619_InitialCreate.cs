using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace IntegrationAssistant.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Companies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Domain = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    NormalizedDomain = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Score = table.Column<int>(type: "int", nullable: false),
                    LastSuccessfulSyncAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Companies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SyncJobs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FinishedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedCount = table.Column<int>(type: "int", nullable: false),
                    UnchangedCount = table.Column<int>(type: "int", nullable: false),
                    UnmatchedCount = table.Column<int>(type: "int", nullable: false),
                    InvalidCount = table.Column<int>(type: "int", nullable: false),
                    FailedCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SyncJobs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SyncJobResults",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    JobId = table.Column<int>(type: "int", nullable: false),
                    CompanyId = table.Column<int>(type: "int", nullable: true),
                    SourceRecordId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Outcome = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    ErrorCode = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ErrorSummary = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SyncJobResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SyncJobResults_SyncJobs_JobId",
                        column: x => x.JobId,
                        principalTable: "SyncJobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Companies",
                columns: new[] { "Id", "Domain", "LastSuccessfulSyncAt", "Name", "NormalizedDomain", "Score" },
                values: new object[,]
                {
                    { 1, "techinnovators1.com", new DateTime(2026, 11, 3, 0, 0, 0, 0, DateTimeKind.Utc), "Tech Innovators 1", "techinnovators1.com", 80 },
                    { 2, "techinnovators2.com", new DateTime(2026, 11, 3, 0, 0, 0, 0, DateTimeKind.Utc), "Tech Innovators 2", "techinnovators2.com", 80 },
                    { 3, "techinnovators3.com", new DateTime(2026, 11, 3, 0, 0, 0, 0, DateTimeKind.Utc), "Tech Innovators 3", "techinnovators3.com", 80 },
                    { 4, "techinnovators4.com", new DateTime(2026, 11, 3, 0, 0, 0, 0, DateTimeKind.Utc), "Tech Innovators 4", "techinnovators4.com", 80 },
                    { 5, "techinnovators5.com", new DateTime(2026, 11, 3, 0, 0, 0, 0, DateTimeKind.Utc), "Tech Innovators 5", "techinnovators5.com", 80 },
                    { 6, "techinnovators6.com", new DateTime(2026, 11, 3, 0, 0, 0, 0, DateTimeKind.Utc), "Tech Innovators 6", "techinnovators6.com", 80 },
                    { 7, "techinnovators7.com", new DateTime(2026, 11, 3, 0, 0, 0, 0, DateTimeKind.Utc), "Tech Innovators 7", "techinnovators7.com", 80 },
                    { 8, "techinnovators8.com", new DateTime(2026, 11, 3, 0, 0, 0, 0, DateTimeKind.Utc), "Tech Innovators 8", "techinnovators8.com", 80 },
                    { 9, "techinnovators9.com", new DateTime(2026, 11, 3, 0, 0, 0, 0, DateTimeKind.Utc), "Tech Innovators 9", "techinnovators9.com", 80 },
                    { 10, "techinnovators10.com", new DateTime(2026, 11, 3, 0, 0, 0, 0, DateTimeKind.Utc), "Tech Innovators 10", "techinnovators10.com", 80 },
                    { 11, "techinnovators11.com", new DateTime(2026, 11, 3, 0, 0, 0, 0, DateTimeKind.Utc), "Tech Innovators 11", "techinnovators11.com", 80 },
                    { 12, "techinnovators12.com", new DateTime(2026, 11, 3, 0, 0, 0, 0, DateTimeKind.Utc), "Tech Innovators 12", "techinnovators12.com", 80 },
                    { 13, "techinnovators13.com", new DateTime(2026, 11, 3, 0, 0, 0, 0, DateTimeKind.Utc), "Tech Innovators 13", "techinnovators13.com", 80 },
                    { 14, "techinnovators14.com", new DateTime(2026, 11, 3, 0, 0, 0, 0, DateTimeKind.Utc), "Tech Innovators 14", "techinnovators14.com", 80 },
                    { 15, "techinnovators15.com", new DateTime(2026, 11, 3, 0, 0, 0, 0, DateTimeKind.Utc), "Tech Innovators 15", "techinnovators15.com", 80 },
                    { 16, "techinnovators16.com", new DateTime(2026, 11, 3, 0, 0, 0, 0, DateTimeKind.Utc), "Tech Innovators 16", "techinnovators16.com", 80 },
                    { 17, "techinnovators17.com", new DateTime(2026, 11, 3, 0, 0, 0, 0, DateTimeKind.Utc), "Tech Innovators 17", "techinnovators17.com", 80 },
                    { 18, "techinnovators18.com", new DateTime(2026, 11, 3, 0, 0, 0, 0, DateTimeKind.Utc), "Tech Innovators 18", "techinnovators18.com", 80 },
                    { 19, "techinnovators19.com", new DateTime(2026, 11, 3, 0, 0, 0, 0, DateTimeKind.Utc), "Tech Innovators 19", "techinnovators19.com", 80 },
                    { 20, "techinnovators20.com", new DateTime(2026, 11, 3, 0, 0, 0, 0, DateTimeKind.Utc), "Tech Innovators 20", "techinnovators20.com", 80 },
                    { 21, "localvendor1.com", new DateTime(2026, 10, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Local Vendor 1", "localvendor1.com", 40 },
                    { 22, "localvendor2.com", new DateTime(2026, 10, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Local Vendor 2", "localvendor2.com", 40 },
                    { 23, "localvendor3.com", new DateTime(2026, 10, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Local Vendor 3", "localvendor3.com", 40 },
                    { 24, "localvendor4.com", new DateTime(2026, 10, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Local Vendor 4", "localvendor4.com", 40 },
                    { 25, "localvendor5.com", new DateTime(2026, 10, 1, 0, 0, 0, 0, DateTimeKind.Utc), "Local Vendor 5", "localvendor5.com", 40 },
                    { 26, "  www.problematic-corp1.com.tr.  ", null, "Problematic Corp 1", "problematic-corp1.com.tr", 15 },
                    { 27, "  www.problematic-corp2.com.tr.  ", null, "Problematic Corp 2", "problematic-corp2.com.tr", 15 },
                    { 28, "  www.problematic-corp3.com.tr.  ", null, "Problematic Corp 3", "problematic-corp3.com.tr", 15 },
                    { 29, "  www.problematic-corp4.com.tr.  ", null, "Problematic Corp 4", "problematic-corp4.com.tr", 15 },
                    { 30, "  www.problematic-corp5.com.tr.  ", null, "Problematic Corp 5", "problematic-corp5.com.tr", 15 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_SyncJobResults_JobId",
                table: "SyncJobResults",
                column: "JobId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Companies");

            migrationBuilder.DropTable(
                name: "SyncJobResults");

            migrationBuilder.DropTable(
                name: "SyncJobs");
        }
    }
}
