using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Spydersoft.HomeLens.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class Pages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LayoutId",
                table: "Devices");

            migrationBuilder.AddColumn<string>(
                name: "From",
                table: "Layouts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PageSeconds",
                table: "Layouts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "RegionSeconds",
                table: "Layouts",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "To",
                table: "Layouts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "NightBrightness",
                table: "Devices",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "NightFrom",
                table: "Devices",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NightTo",
                table: "Devices",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Pages",
                table: "Devices",
                type: "text",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "From",
                table: "Layouts");

            migrationBuilder.DropColumn(
                name: "PageSeconds",
                table: "Layouts");

            migrationBuilder.DropColumn(
                name: "RegionSeconds",
                table: "Layouts");

            migrationBuilder.DropColumn(
                name: "To",
                table: "Layouts");

            migrationBuilder.DropColumn(
                name: "NightBrightness",
                table: "Devices");

            migrationBuilder.DropColumn(
                name: "NightFrom",
                table: "Devices");

            migrationBuilder.DropColumn(
                name: "NightTo",
                table: "Devices");

            migrationBuilder.DropColumn(
                name: "Pages",
                table: "Devices");

            migrationBuilder.AddColumn<Guid>(
                name: "LayoutId",
                table: "Devices",
                type: "uuid",
                nullable: true);
        }
    }
}
