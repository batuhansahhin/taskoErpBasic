using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveLitePlacesAndPartyExtras : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StockSalesPlaces");

            migrationBuilder.DropTable(
                name: "StockSupplyPlaces");

            migrationBuilder.DropColumn(
                name: "EInvoiceUrnPostCode",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "MersisNo",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "SalesNote",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "SpendingUnitTaxNumber",
                table: "Suppliers");

            migrationBuilder.DropColumn(
                name: "EInvoiceUrnPostCode",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "MersisNo",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "SalesNote",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "SpendingUnitTaxNumber",
                table: "Customers");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EInvoiceUrnPostCode",
                table: "Suppliers",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MersisNo",
                table: "Suppliers",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SalesNote",
                table: "Suppliers",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SpendingUnitTaxNumber",
                table: "Suppliers",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EInvoiceUrnPostCode",
                table: "Customers",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MersisNo",
                table: "Customers",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SalesNote",
                table: "Customers",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SpendingUnitTaxNumber",
                table: "Customers",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StockSalesPlaces",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    StockCardId = table.Column<int>(type: "int", nullable: false),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CustomerStockCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockSalesPlaces", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockSalesPlaces_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockSalesPlaces_Product_StockCardId",
                        column: x => x.StockCardId,
                        principalTable: "Product",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StockSupplyPlaces",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StockCardId = table.Column<int>(type: "int", nullable: false),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SupplierStockCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockSupplyPlaces", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockSupplyPlaces_Product_StockCardId",
                        column: x => x.StockCardId,
                        principalTable: "Product",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StockSupplyPlaces_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockSalesPlaces_CustomerId",
                table: "StockSalesPlaces",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_StockSalesPlaces_StockCardId_CustomerId",
                table: "StockSalesPlaces",
                columns: new[] { "StockCardId", "CustomerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockSupplyPlaces_StockCardId_SupplierId",
                table: "StockSupplyPlaces",
                columns: new[] { "StockCardId", "SupplierId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockSupplyPlaces_SupplierId",
                table: "StockSupplyPlaces",
                column: "SupplierId");
        }
    }
}
