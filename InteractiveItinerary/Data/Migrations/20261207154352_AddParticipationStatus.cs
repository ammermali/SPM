using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InteractiveItinerary.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddParticipationStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ParticipationStatus",
                table: "Itineraries",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Itineraries_ParticipationStatus",
                table: "Itineraries",
                column: "ParticipationStatus");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Itineraries_ParticipationStatus",
                table: "Itineraries",
                sql: "\"ParticipationStatus\" IN ('CLOSED', 'OPEN')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Itineraries_ParticipationStatus",
                table: "Itineraries");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Itineraries_ParticipationStatus",
                table: "Itineraries");

            migrationBuilder.DropColumn(
                name: "ParticipationStatus",
                table: "Itineraries");
        }
    }
}
