using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PojejMe.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class RazporedKuhanja : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DezurstvaKuhanja",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    GospodinjstvoId = table.Column<int>(type: "int", nullable: false),
                    Datum = table.Column<DateOnly>(type: "date", nullable: false),
                    Obrok = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    KuharId = table.Column<int>(type: "int", nullable: false),
                    DodelilId = table.Column<int>(type: "int", nullable: false),
                    DodeljenoOb = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DezurstvaKuhanja", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DezurstvaKuhanja_Gospodinjstva_GospodinjstvoId",
                        column: x => x.GospodinjstvoId,
                        principalTable: "Gospodinjstva",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DezurstvaKuhanja_Uporabniki_DodelilId",
                        column: x => x.DodelilId,
                        principalTable: "Uporabniki",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DezurstvaKuhanja_Uporabniki_KuharId",
                        column: x => x.KuharId,
                        principalTable: "Uporabniki",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ZamenjaveKuhanja",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    DezurstvoId = table.Column<int>(type: "int", nullable: false),
                    ProtiDezurstvoId = table.Column<int>(type: "int", nullable: true),
                    PredlagalId = table.Column<int>(type: "int", nullable: false),
                    PrejemnikId = table.Column<int>(type: "int", nullable: false),
                    Sporocilo = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Stanje = table.Column<string>(type: "varchar(15)", maxLength: 15, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    UstvarjenoOb = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    OdgovorjenoOb = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ZamenjaveKuhanja", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ZamenjaveKuhanja_DezurstvaKuhanja_DezurstvoId",
                        column: x => x.DezurstvoId,
                        principalTable: "DezurstvaKuhanja",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ZamenjaveKuhanja_DezurstvaKuhanja_ProtiDezurstvoId",
                        column: x => x.ProtiDezurstvoId,
                        principalTable: "DezurstvaKuhanja",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ZamenjaveKuhanja_Uporabniki_PredlagalId",
                        column: x => x.PredlagalId,
                        principalTable: "Uporabniki",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ZamenjaveKuhanja_Uporabniki_PrejemnikId",
                        column: x => x.PrejemnikId,
                        principalTable: "Uporabniki",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_DezurstvaKuhanja_DodelilId",
                table: "DezurstvaKuhanja",
                column: "DodelilId");

            migrationBuilder.CreateIndex(
                name: "IX_DezurstvaKuhanja_GospodinjstvoId_Datum_Obrok",
                table: "DezurstvaKuhanja",
                columns: new[] { "GospodinjstvoId", "Datum", "Obrok" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DezurstvaKuhanja_KuharId",
                table: "DezurstvaKuhanja",
                column: "KuharId");

            migrationBuilder.CreateIndex(
                name: "IX_ZamenjaveKuhanja_DezurstvoId",
                table: "ZamenjaveKuhanja",
                column: "DezurstvoId");

            migrationBuilder.CreateIndex(
                name: "IX_ZamenjaveKuhanja_PredlagalId",
                table: "ZamenjaveKuhanja",
                column: "PredlagalId");

            migrationBuilder.CreateIndex(
                name: "IX_ZamenjaveKuhanja_PrejemnikId",
                table: "ZamenjaveKuhanja",
                column: "PrejemnikId");

            migrationBuilder.CreateIndex(
                name: "IX_ZamenjaveKuhanja_ProtiDezurstvoId",
                table: "ZamenjaveKuhanja",
                column: "ProtiDezurstvoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ZamenjaveKuhanja");

            migrationBuilder.DropTable(
                name: "DezurstvaKuhanja");
        }
    }
}
