using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PojejMe.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class DeljenjeViskov : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Viski",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    GospodinjstvoId = table.Column<int>(type: "int", nullable: false),
                    ObjavilId = table.Column<int>(type: "int", nullable: false),
                    ZalogaId = table.Column<int>(type: "int", nullable: true),
                    ZiviloId = table.Column<int>(type: "int", nullable: false),
                    Kolicina = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    Enota = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RokUporabnosti = table.Column<DateOnly>(type: "date", nullable: true),
                    Opis = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    KrajPrevzema = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Stanje = table.Column<string>(type: "varchar(15)", maxLength: 15, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ObjavljenoOb = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    RezerviralId = table.Column<int>(type: "int", nullable: true),
                    RezerviranoOb = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    PrevzetoOb = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Viski", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Viski_Gospodinjstva_GospodinjstvoId",
                        column: x => x.GospodinjstvoId,
                        principalTable: "Gospodinjstva",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Viski_Uporabniki_ObjavilId",
                        column: x => x.ObjavilId,
                        principalTable: "Uporabniki",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Viski_Uporabniki_RezerviralId",
                        column: x => x.RezerviralId,
                        principalTable: "Uporabniki",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Viski_ZalogeShrambe_ZalogaId",
                        column: x => x.ZalogaId,
                        principalTable: "ZalogeShrambe",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Viski_Zivila_ZiviloId",
                        column: x => x.ZiviloId,
                        principalTable: "Zivila",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Viski_GospodinjstvoId",
                table: "Viski",
                column: "GospodinjstvoId");

            migrationBuilder.CreateIndex(
                name: "IX_Viski_ObjavilId",
                table: "Viski",
                column: "ObjavilId");

            migrationBuilder.CreateIndex(
                name: "IX_Viski_RezerviralId",
                table: "Viski",
                column: "RezerviralId");

            migrationBuilder.CreateIndex(
                name: "IX_Viski_Stanje",
                table: "Viski",
                column: "Stanje");

            migrationBuilder.CreateIndex(
                name: "IX_Viski_ZalogaId",
                table: "Viski",
                column: "ZalogaId");

            migrationBuilder.CreateIndex(
                name: "IX_Viski_ZiviloId",
                table: "Viski",
                column: "ZiviloId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Viski");
        }
    }
}
