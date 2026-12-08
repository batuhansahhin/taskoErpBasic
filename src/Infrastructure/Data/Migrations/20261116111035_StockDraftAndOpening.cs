using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class StockDraftAndOpening : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CustomerId",
                table: "StockDocuments",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MovementSign",
                table: "StockDocuments",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockDocuments_CustomerId",
                table: "StockDocuments",
                column: "CustomerId");

            migrationBuilder.AddForeignKey(
                name: "FK_StockDocuments_Customers_CustomerId",
                table: "StockDocuments",
                column: "CustomerId",
                principalTable: "Customers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockDocuments_Customers_CustomerId",
                table: "StockDocuments");

            migrationBuilder.DropIndex(
                name: "IX_StockDocuments_CustomerId",
                table: "StockDocuments");

            migrationBuilder.DropColumn(
                name: "CustomerId",
                table: "StockDocuments");

            migrationBuilder.DropColumn(
                name: "MovementSign",
                table: "StockDocuments");
        }
    }
}
