using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PojejMe.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class OsebnaZivila : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LastnikId",
                table: "ZalogeShrambe",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ZalogeShrambe_LastnikId",
                table: "ZalogeShrambe",
                column: "LastnikId");

            migrationBuilder.AddForeignKey(
                name: "FK_ZalogeShrambe_Uporabniki_LastnikId",
                table: "ZalogeShrambe",
                column: "LastnikId",
                principalTable: "Uporabniki",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ZalogeShrambe_Uporabniki_LastnikId",
                table: "ZalogeShrambe");

            migrationBuilder.DropIndex(
                name: "IX_ZalogeShrambe_LastnikId",
                table: "ZalogeShrambe");

            migrationBuilder.DropColumn(
                name: "LastnikId",
                table: "ZalogeShrambe");
        }
    }
}
