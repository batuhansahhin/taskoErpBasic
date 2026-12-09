using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class MakeBankSwiftOptional : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Banks_CompanyId_SwiftCode",
                table: "Banks");

            migrationBuilder.AlterColumn<string>(
                name: "SwiftCode",
                table: "Banks",
                type: "nvarchar(11)",
                maxLength: 11,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(11)",
                oldMaxLength: 11);

            migrationBuilder.CreateIndex(
                name: "IX_Banks_CompanyId_SwiftCode",
                table: "Banks",
                columns: new[] { "CompanyId", "SwiftCode" },
                unique: true,
                filter: "[SwiftCode] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Banks_CompanyId_SwiftCode",
                table: "Banks");

            migrationBuilder.AlterColumn<string>(
                name: "SwiftCode",
                table: "Banks",
                type: "nvarchar(11)",
                maxLength: 11,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(11)",
                oldMaxLength: 11,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Banks_CompanyId_SwiftCode",
                table: "Banks",
                columns: new[] { "CompanyId", "SwiftCode" },
                unique: true);
        }
    }
}
