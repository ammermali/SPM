using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InteractiveItinerary.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddParticipationHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ParticipationHistories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ItineraryId = table.Column<int>(type: "INTEGER", nullable: false),
                    EditorId = table.Column<int>(type: "INTEGER", nullable: false),
                    PreviousStatus = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    NewStatus = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    ChangedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ParticipationHistories", x => x.Id);
                    table.CheckConstraint("CK_ParticipationHistories_NewStatus", "\"NewStatus\" IN ('CLOSED', 'OPEN')");
                    table.CheckConstraint("CK_ParticipationHistories_PreviousStatus", "\"PreviousStatus\" IN ('CLOSED', 'OPEN')");
                    table.ForeignKey(
                        name: "FK_ParticipationHistories_Itineraries_ItineraryId",
                        column: x => x.ItineraryId,
                        principalTable: "Itineraries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ParticipationHistories_ItineraryId_ChangedAtUtc",
                table: "ParticipationHistories",
                columns: new[] { "ItineraryId", "ChangedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ParticipationHistories");
        }
    }
}
