using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddEArchiveInvoiceStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "InvoiceError",
                table: "StockDocuments",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "InvoiceErrorAt",
                table: "StockDocuments",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "InvoiceEttn",
                table: "StockDocuments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvoicePdfUrl",
                table: "StockDocuments",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockDocuments_InvoiceEttn",
                table: "StockDocuments",
                column: "InvoiceEttn",
                unique: true,
                filter: "[InvoiceEttn] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StockDocuments_InvoiceEttn",
                table: "StockDocuments");

            migrationBuilder.DropColumn(
                name: "InvoiceError",
                table: "StockDocuments");

            migrationBuilder.DropColumn(
                name: "InvoiceErrorAt",
                table: "StockDocuments");

            migrationBuilder.DropColumn(
                name: "InvoiceEttn",
                table: "StockDocuments");

            migrationBuilder.DropColumn(
                name: "InvoicePdfUrl",
                table: "StockDocuments");
        }
    }
}
