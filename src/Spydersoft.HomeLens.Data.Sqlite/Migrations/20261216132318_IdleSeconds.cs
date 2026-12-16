using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Spydersoft.HomeLens.Data.Sqlite.Migrations
{
    /// <inheritdoc />
    public partial class IdleSeconds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "IdleSeconds",
                table: "Devices",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IdleSeconds",
                table: "Devices");
        }
    }
}
