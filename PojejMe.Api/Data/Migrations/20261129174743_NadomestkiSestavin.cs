using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PojejMe.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class NadomestkiSestavin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "NadomestkiZivil",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    ZiviloId = table.Column<int>(type: "int", nullable: false),
                    NadomestekId = table.Column<int>(type: "int", nullable: false),
                    Razmerje = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    Opomba = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NadomestkiZivil", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NadomestkiZivil_Zivila_NadomestekId",
                        column: x => x.NadomestekId,
                        principalTable: "Zivila",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_NadomestkiZivil_Zivila_ZiviloId",
                        column: x => x.ZiviloId,
                        principalTable: "Zivila",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_NadomestkiZivil_NadomestekId",
                table: "NadomestkiZivil",
                column: "NadomestekId");

            migrationBuilder.CreateIndex(
                name: "IX_NadomestkiZivil_ZiviloId_NadomestekId",
                table: "NadomestkiZivil",
                columns: new[] { "ZiviloId", "NadomestekId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "NadomestkiZivil");
        }
    }
}
