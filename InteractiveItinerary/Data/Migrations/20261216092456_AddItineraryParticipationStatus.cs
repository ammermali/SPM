using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InteractiveItinerary.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddItineraryParticipationStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The column was introduced by AddParticipationStatus with an empty default; backfill any
            // non-valid values to CLOSED before the column default is set to 'CLOSED'.
            migrationBuilder.Sql(
                "UPDATE \"Itineraries\" SET \"ParticipationStatus\" = 'CLOSED' " +
                "WHERE \"ParticipationStatus\" IS NULL OR \"ParticipationStatus\" NOT IN ('CLOSED', 'OPEN');");

            migrationBuilder.AlterColumn<string>(
                name: "ParticipationStatus",
                table: "Itineraries",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "CLOSED",
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldMaxLength: 20);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "ParticipationStatus",
                table: "Itineraries",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "TEXT",
                oldMaxLength: 20,
                oldDefaultValue: "CLOSED");
        }
    }
}
