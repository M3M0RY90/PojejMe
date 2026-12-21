using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PojejMe.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class SezonskaZivila : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SezonaDo",
                table: "Zivila",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SezonaOd",
                table: "Zivila",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SezonaDo",
                table: "Zivila");

            migrationBuilder.DropColumn(
                name: "SezonaOd",
                table: "Zivila");
        }
    }
}
