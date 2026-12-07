using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InteractiveItinerary.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddEditorAndSegments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EditorId",
                table: "Itineraries",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "Editors",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Editors", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Segments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ItineraryId = table.Column<int>(type: "INTEGER", nullable: false),
                    SequenceIndex = table.Column<int>(type: "INTEGER", nullable: false),
                    FromStopId = table.Column<int>(type: "INTEGER", nullable: false),
                    ToStopId = table.Column<int>(type: "INTEGER", nullable: false),
                    DistanceMeters = table.Column<double>(type: "REAL", nullable: false),
                    DurationSeconds = table.Column<double>(type: "REAL", nullable: false),
                    Polyline = table.Column<string>(type: "TEXT", maxLength: 20000, nullable: false),
                    IsEstimatedFallback = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Segments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Segments_Itineraries_ItineraryId",
                        column: x => x.ItineraryId,
                        principalTable: "Itineraries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Segments_Stops_FromStopId",
                        column: x => x.FromStopId,
                        principalTable: "Stops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Segments_Stops_ToStopId",
                        column: x => x.ToStopId,
                        principalTable: "Stops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "Editors",
                columns: new[] { "Id", "Name" },
                values: new object[] { 1, "Default Editor" });

            migrationBuilder.CreateIndex(
                name: "IX_Itineraries_EditorId",
                table: "Itineraries",
                column: "EditorId");

            migrationBuilder.CreateIndex(
                name: "IX_Segments_FromStopId",
                table: "Segments",
                column: "FromStopId");

            migrationBuilder.CreateIndex(
                name: "IX_Segments_ItineraryId_SequenceIndex",
                table: "Segments",
                columns: new[] { "ItineraryId", "SequenceIndex" });

            migrationBuilder.CreateIndex(
                name: "IX_Segments_ToStopId",
                table: "Segments",
                column: "ToStopId");

            migrationBuilder.AddForeignKey(
                name: "FK_Itineraries_Editors_EditorId",
                table: "Itineraries",
                column: "EditorId",
                principalTable: "Editors",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Itineraries_Editors_EditorId",
                table: "Itineraries");

            migrationBuilder.DropTable(
                name: "Editors");

            migrationBuilder.DropTable(
                name: "Segments");

            migrationBuilder.DropIndex(
                name: "IX_Itineraries_EditorId",
                table: "Itineraries");

            migrationBuilder.DropColumn(
                name: "EditorId",
                table: "Itineraries");
        }
    }
}
