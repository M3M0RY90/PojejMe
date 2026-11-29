using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PojejMe.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Iteracija2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "Cena",
                table: "Zivila",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CenaEnota",
                table: "Zivila",
                type: "varchar(10)",
                maxLength: 10,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<bool>(
                name: "Blokiran",
                table: "Uporabniki",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "ObvestilaDniVnaprej",
                table: "Uporabniki",
                type: "int",
                nullable: false,
                defaultValue: 3);

            migrationBuilder.AddColumn<bool>(
                name: "ObvestilaEPosta",
                table: "Uporabniki",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Vloga",
                table: "Uporabniki",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "Obvestila",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    UporabnikId = table.Column<int>(type: "int", nullable: false),
                    ZalogaId = table.Column<int>(type: "int", nullable: false),
                    Zivilo = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RokUporabnosti = table.Column<DateOnly>(type: "date", nullable: false),
                    Sporocilo = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    UstvarjenoOb = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Prebrano = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    EpostaPoslana = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Obvestila", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Obvestila_Uporabniki_UporabnikId",
                        column: x => x.UporabnikId,
                        principalTable: "Uporabniki",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.UpdateData(
                table: "Uporabniki",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "Blokiran", "ObvestilaDniVnaprej", "ObvestilaEPosta", "Vloga" },
                values: new object[] { false, 3, false, 0 });

            migrationBuilder.UpdateData(
                table: "Uporabniki",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "Blokiran", "ObvestilaDniVnaprej", "ObvestilaEPosta", "Vloga" },
                values: new object[] { false, 3, false, 0 });

            migrationBuilder.UpdateData(
                table: "Uporabniki",
                keyColumn: "Id",
                keyValue: 3,
                columns: new[] { "Blokiran", "ObvestilaDniVnaprej", "ObvestilaEPosta", "Vloga" },
                values: new object[] { false, 3, false, 0 });

            migrationBuilder.CreateIndex(
                name: "IX_Obvestila_UporabnikId_ZalogaId",
                table: "Obvestila",
                columns: new[] { "UporabnikId", "ZalogaId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Obvestila");

            migrationBuilder.DropColumn(
                name: "Cena",
                table: "Zivila");

            migrationBuilder.DropColumn(
                name: "CenaEnota",
                table: "Zivila");

            migrationBuilder.DropColumn(
                name: "Blokiran",
                table: "Uporabniki");

            migrationBuilder.DropColumn(
                name: "ObvestilaDniVnaprej",
                table: "Uporabniki");

            migrationBuilder.DropColumn(
                name: "ObvestilaEPosta",
                table: "Uporabniki");

            migrationBuilder.DropColumn(
                name: "Vloga",
                table: "Uporabniki");
        }
    }
}
