using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class EArchiveInvoiceCancellation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CancelledInvoiceNo",
                table: "StockDocuments",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "InvoiceCancelledAt",
                table: "StockDocuments",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockDocuments_CompanyId_InvoiceNo",
                table: "StockDocuments",
                columns: new[] { "CompanyId", "InvoiceNo" },
                unique: true,
                filter: "[InvoiceNo] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockDocuments_CompanyId_InvoiceNo",
                table: "StockDocuments");

            migrationBuilder.DropColumn(
                name: "CancelledInvoiceNo",
                table: "StockDocuments");

            migrationBuilder.DropColumn(
                name: "InvoiceCancelledAt",
                table: "StockDocuments");
        }
    }
}
