using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InteractiveItinerary.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddItineraryPublishedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "PublishedAt",
                table: "Itineraries",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Itineraries_PublishedAt",
                table: "Itineraries",
                sql: "\"Status\" <> 'PUBLISHED' OR \"PublishedAt\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Itineraries_PublishedAt",
                table: "Itineraries");

            migrationBuilder.DropColumn(
                name: "PublishedAt",
                table: "Itineraries");
        }
    }
}
