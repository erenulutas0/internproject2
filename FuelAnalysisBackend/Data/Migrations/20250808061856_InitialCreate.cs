using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FuelAnalysisBackend.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AnalysisData",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Plaka = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    FiloAdi = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    IstasyonAdi = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    SatisBaslangic = table.Column<DateTime>(type: "TEXT", nullable: false),
                    SatisBitis = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Litre = table.Column<decimal>(type: "TEXT", precision: 10, scale: 2, nullable: false),
                    Tutar = table.Column<decimal>(type: "TEXT", precision: 10, scale: 2, nullable: false),
                    YakıtTipi = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    AnalizTarihi = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnalysisData", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Username = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Email = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    PasswordHash = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "Users",
                columns: new[] { "Id", "CreatedAt", "Email", "IsActive", "PasswordHash", "Username" },
                values: new object[] { 1, new DateTime(2025, 8, 8, 6, 18, 54, 961, DateTimeKind.Utc).AddTicks(3804), "admin@fuelanalysis.com", true, "$2a$11$arVEEHFW1LwIL3Ir9kUMcufl8eqVWwvNwnCYX0BP4GVnxife0izIu", "admin" });

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_Username",
                table: "Users",
                column: "Username",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AnalysisData");

            migrationBuilder.DropTable(
                name: "Users");
        }
    }
}
