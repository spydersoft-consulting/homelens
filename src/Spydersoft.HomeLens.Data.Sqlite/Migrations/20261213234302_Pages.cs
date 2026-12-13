using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Spydersoft.HomeLens.Data.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class Pages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "LayoutId",
                table: "Devices",
                newName: "NightTo");

            migrationBuilder.AddColumn<string>(
                name: "From",
                table: "Layouts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PageSeconds",
                table: "Layouts",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "RegionSeconds",
                table: "Layouts",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "To",
                table: "Layouts",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "NightBrightness",
                table: "Devices",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "NightFrom",
                table: "Devices",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Pages",
                table: "Devices",
                type: "TEXT",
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
                name: "Pages",
                table: "Devices");

            migrationBuilder.RenameColumn(
                name: "NightTo",
                table: "Devices",
                newName: "LayoutId");
        }
    }
}
