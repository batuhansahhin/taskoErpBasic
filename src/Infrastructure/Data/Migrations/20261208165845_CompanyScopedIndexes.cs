using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class CompanyScopedIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockLedgerEntries_StockCardId_WarehouseId",
                table: "StockLedgerEntries");

            migrationBuilder.DropIndex(
                name: "IX_B2CCoupon_Code",
                table: "B2CCoupon");

            migrationBuilder.CreateIndex(
                name: "IX_StockLedgerEntries_CompanyId_StockCardId_WarehouseId",
                table: "StockLedgerEntries",
                columns: new[] { "CompanyId", "StockCardId", "WarehouseId" });

            migrationBuilder.CreateIndex(
                name: "IX_B2CCoupon_CompanyId_Code",
                table: "B2CCoupon",
                columns: new[] { "CompanyId", "Code" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockLedgerEntries_CompanyId_StockCardId_WarehouseId",
                table: "StockLedgerEntries");

            migrationBuilder.DropIndex(
                name: "IX_B2CCoupon_CompanyId_Code",
                table: "B2CCoupon");

            migrationBuilder.CreateIndex(
                name: "IX_StockLedgerEntries_StockCardId_WarehouseId",
                table: "StockLedgerEntries",
                columns: new[] { "StockCardId", "WarehouseId" });

            migrationBuilder.CreateIndex(
                name: "IX_B2CCoupon_Code",
                table: "B2CCoupon",
                column: "Code",
                unique: true);
        }
    }
}
