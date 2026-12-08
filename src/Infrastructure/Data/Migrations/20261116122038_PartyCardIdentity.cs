using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class PartyCardIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "InvoiceAddress",
                table: "Suppliers",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvoiceCity",
                table: "Suppliers",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvoiceDistrict",
                table: "Suppliers",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Suppliers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "PartyKind",
                table: "Suppliers",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SupplierId",
                table: "StockDocuments",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvoiceAddress",
                table: "Customers",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvoiceCity",
                table: "Customers",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvoiceDistrict",
                table: "Customers",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PartyKind",
                table: "Customers",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_StockDocuments_SupplierId",
                table: "StockDocuments",
                column: "SupplierId");

            migrationBuilder.AddForeignKey(
                name: "FK_StockDocuments_Suppliers_SupplierId",
                table: "StockDocuments",
                column: "SupplierId",
                principalTable: "Suppliers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockDocuments_Suppliers_SupplierId",
                table: "StockDocuments");

            migrationBuilder.DropIndex(
                name: "IX_StockDocuments_SupplierId",
                table: "StockDocuments");

            migrationBuilder.DropColumn(
                name: "InvoiceAddress",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "InvoiceCity",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "InvoiceDistrict",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "PartyKind",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "SupplierId",
                table: "StockDocuments");

            migrationBuilder.DropColumn(
                name: "InvoiceAddress",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "InvoiceCity",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "InvoiceDistrict",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "PartyKind",
                table: "Customers");
        }
    }
}
