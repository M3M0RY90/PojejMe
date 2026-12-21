using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PojejMe.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class TedenskiJedilnik : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ObrokiJedilnika",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    GospodinjstvoId = table.Column<int>(type: "int", nullable: false),
                    Datum = table.Column<DateOnly>(type: "date", nullable: false),
                    Obrok = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ReceptId = table.Column<int>(type: "int", nullable: false),
                    SteviloPorcij = table.Column<int>(type: "int", nullable: false),
                    Opomba = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DodalId = table.Column<int>(type: "int", nullable: false),
                    DodanoOb = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ObrokiJedilnika", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ObrokiJedilnika_Gospodinjstva_GospodinjstvoId",
                        column: x => x.GospodinjstvoId,
                        principalTable: "Gospodinjstva",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ObrokiJedilnika_Recepti_ReceptId",
                        column: x => x.ReceptId,
                        principalTable: "Recepti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ObrokiJedilnika_Uporabniki_DodalId",
                        column: x => x.DodalId,
                        principalTable: "Uporabniki",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ObrokiJedilnika_DodalId",
                table: "ObrokiJedilnika",
                column: "DodalId");

            migrationBuilder.CreateIndex(
                name: "IX_ObrokiJedilnika_GospodinjstvoId_Datum",
                table: "ObrokiJedilnika",
                columns: new[] { "GospodinjstvoId", "Datum" });

            migrationBuilder.CreateIndex(
                name: "IX_ObrokiJedilnika_ReceptId",
                table: "ObrokiJedilnika",
                column: "ReceptId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ObrokiJedilnika");
        }
    }
}
