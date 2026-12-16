using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InteractiveItinerary.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddExperiencesTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Experiences",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ItineraryId = table.Column<int>(type: "INTEGER", nullable: false),
                    FromStopId = table.Column<int>(type: "INTEGER", nullable: false),
                    ToStopId = table.Column<int>(type: "INTEGER", nullable: false),
                    OperatorId = table.Column<int>(type: "INTEGER", nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    PriceIndication = table.Column<decimal>(type: "TEXT", nullable: false),
                    DetourDurationSeconds = table.Column<double>(type: "REAL", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false, defaultValue: "PENDING"),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Address = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    Latitude = table.Column<double>(type: "REAL", nullable: false),
                    Longitude = table.Column<double>(type: "REAL", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Experiences", x => x.Id);
                    table.CheckConstraint("CK_Experiences_Address_NotEmpty", "length(trim(\"Address\")) > 0");
                    table.CheckConstraint("CK_Experiences_Description_NotEmpty", "length(trim(\"Description\")) > 0");
                    table.CheckConstraint("CK_Experiences_DetourDurationSeconds", "\"DetourDurationSeconds\" >= 0");
                    table.CheckConstraint("CK_Experiences_Latitude", "\"Latitude\" BETWEEN -90 AND 90");
                    table.CheckConstraint("CK_Experiences_Longitude", "\"Longitude\" BETWEEN -180 AND 180");
                    table.CheckConstraint("CK_Experiences_PriceIndication", "\"PriceIndication\" >= 0");
                    table.CheckConstraint("CK_Experiences_Status", "\"Status\" IN ('PENDING', 'APPROVED', 'REJECTED')");
                    table.CheckConstraint("CK_Experiences_Title_NotEmpty", "length(trim(\"Title\")) > 0");
                    table.ForeignKey(
                        name: "FK_Experiences_Itineraries_ItineraryId",
                        column: x => x.ItineraryId,
                        principalTable: "Itineraries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Experiences_Stops_FromStopId",
                        column: x => x.FromStopId,
                        principalTable: "Stops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Experiences_Stops_ToStopId",
                        column: x => x.ToStopId,
                        principalTable: "Stops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Experiences_FromStopId",
                table: "Experiences",
                column: "FromStopId");

            migrationBuilder.CreateIndex(
                name: "IX_Experiences_ItineraryId",
                table: "Experiences",
                column: "ItineraryId");

            migrationBuilder.CreateIndex(
                name: "IX_Experiences_ItineraryId_FromStopId_ToStopId",
                table: "Experiences",
                columns: new[] { "ItineraryId", "FromStopId", "ToStopId" });

            migrationBuilder.CreateIndex(
                name: "IX_Experiences_Status",
                table: "Experiences",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_Experiences_ToStopId",
                table: "Experiences",
                column: "ToStopId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Experiences");
        }
    }
}
