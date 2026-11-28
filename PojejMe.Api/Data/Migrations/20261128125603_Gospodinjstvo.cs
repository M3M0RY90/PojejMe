using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PojejMe.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Gospodinjstvo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Koda",
                table: "Gospodinjstva",
                type: "varchar(8)",
                maxLength: 8,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "KodaPoteceOb",
                table: "Gospodinjstva",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "Gospodinjstva",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "Koda", "KodaPoteceOb" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "Gospodinjstva",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "Koda", "KodaPoteceOb" },
                values: new object[] { null, null });

            migrationBuilder.CreateIndex(
                name: "IX_Gospodinjstva_Koda",
                table: "Gospodinjstva",
                column: "Koda",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Gospodinjstva_Koda",
                table: "Gospodinjstva");

            migrationBuilder.DropColumn(
                name: "Koda",
                table: "Gospodinjstva");

            migrationBuilder.DropColumn(
                name: "KodaPoteceOb",
                table: "Gospodinjstva");
        }
    }
}
