using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RoyalVilla_API.Migrations
{
    /// <inheritdoc />
    public partial class Updated_OutlookMessage_ProcessTime_To_DateTime_DT : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ProcessedTime",
                table: "OutlookMessages");

            migrationBuilder.AddColumn<DateTime>(
                name: "ProcessedTime",
                table: "OutlookMessages",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ProcessedTime",
                table: "OutlookMessages");

            migrationBuilder.AddColumn<int>(
                name: "ProcessedTime",
                table: "OutlookMessages",
                type: "int",
                nullable: true);
        }
    }
}
