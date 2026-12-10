using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class SaleReturnSourceDocument : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SourceDocumentId",
                table: "StockDocuments",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockDocuments_SourceDocumentId",
                table: "StockDocuments",
                column: "SourceDocumentId");

            migrationBuilder.AddForeignKey(
                name: "FK_StockDocuments_StockDocuments_SourceDocumentId",
                table: "StockDocuments",
                column: "SourceDocumentId",
                principalTable: "StockDocuments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockDocuments_StockDocuments_SourceDocumentId",
                table: "StockDocuments");

            migrationBuilder.DropIndex(
                name: "IX_StockDocuments_SourceDocumentId",
                table: "StockDocuments");

            migrationBuilder.DropColumn(
                name: "SourceDocumentId",
                table: "StockDocuments");
        }
    }
}
