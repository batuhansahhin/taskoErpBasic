using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class WarehouseTransferTarget : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TargetWarehouseId",
                table: "StockDocuments",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockDocuments_TargetWarehouseId",
                table: "StockDocuments",
                column: "TargetWarehouseId");

            migrationBuilder.AddForeignKey(
                name: "FK_StockDocuments_Warehouses_TargetWarehouseId",
                table: "StockDocuments",
                column: "TargetWarehouseId",
                principalTable: "Warehouses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockDocuments_Warehouses_TargetWarehouseId",
                table: "StockDocuments");

            migrationBuilder.DropIndex(
                name: "IX_StockDocuments_TargetWarehouseId",
                table: "StockDocuments");

            migrationBuilder.DropColumn(
                name: "TargetWarehouseId",
                table: "StockDocuments");
        }
    }
}
