using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddManualEArchiveInvoice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "InvoiceDate",
                table: "StockDocuments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvoicePdfToken",
                table: "StockDocuments",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockDocuments_InvoicePdfToken",
                table: "StockDocuments",
                column: "InvoicePdfToken",
                unique: true,
                filter: "[InvoicePdfToken] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockDocuments_InvoicePdfToken",
                table: "StockDocuments");

            migrationBuilder.DropColumn(
                name: "InvoiceDate",
                table: "StockDocuments");

            migrationBuilder.DropColumn(
                name: "InvoicePdfToken",
                table: "StockDocuments");
        }
    }
}
