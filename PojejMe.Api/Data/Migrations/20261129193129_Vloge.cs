using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PojejMe.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Vloge : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "JeLastnik",
                table: "Uporabniki",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.UpdateData(
                table: "Uporabniki",
                keyColumn: "Id",
                keyValue: 1,
                column: "JeLastnik",
                value: true);

            migrationBuilder.UpdateData(
                table: "Uporabniki",
                keyColumn: "Id",
                keyValue: 2,
                column: "JeLastnik",
                value: false);

            migrationBuilder.UpdateData(
                table: "Uporabniki",
                keyColumn: "Id",
                keyValue: 3,
                column: "JeLastnik",
                value: true);

            // obstoječim gospodinjstvom (registrirani uporabniki, ki so že v bazi) določimo lastnika:
            // najstarejši član (najmanjši Id) postane lastnik
            migrationBuilder.Sql(@"
                UPDATE Uporabniki u
                JOIN (SELECT GospodinjstvoId, MIN(Id) AS Id FROM Uporabniki GROUP BY GospodinjstvoId) m
                  ON u.Id = m.Id
                SET u.JeLastnik = 1;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "JeLastnik",
                table: "Uporabniki");
        }
    }
}