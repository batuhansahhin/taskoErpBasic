using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <summary>
    /// Sprint 2.7 (stok kartı tablosu <c>Product</c>): mağaza ve web satış fiyatı stok kartına taşınır; fiyat listeleri ve kart fiyat geçmişi kaldırılır.
    /// Veri taşıma tablolar silinmeden önce çalışır. Gövde elle yazılmıştır; Designer ve snapshot EF tarafından
    /// üretilip <c>Data/Migrations</c> altında durur (aynı partial sınıf).
    /// </summary>
    public partial class MoveSalesPricesToStockCard : Migration
    {
        private static readonly string[] PartyTables = ["Customers", "Suppliers"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "StorePrice",
                table: "Product",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "WebPrice",
                table: "Product",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            // Channel: Store = 1, B2C = 5. Mağaza fiyatı aktif mağaza kanal satırından; web fiyatı vitrin listesinden,
            // yoksa B2C kanal satırından, o da yoksa mağaza fiyatından gelir.
            migrationBuilder.Sql("""
                UPDATE sc SET StorePrice = p.SalePrice
                FROM Product sc
                JOIN (SELECT StockCardId, MAX(SalePrice) AS SalePrice
                      FROM ProductChannelPrice
                      WHERE Channel = 1 AND IsActive = 1 AND SalePrice > 0
                      GROUP BY StockCardId) p ON p.StockCardId = sc.Id;

                UPDATE sc SET WebPrice = l.B2CPrice
                FROM Product sc
                JOIN B2CProductListings l ON l.ProductId = sc.Id
                WHERE l.B2CPrice > 0;

                UPDATE sc SET WebPrice = p.SalePrice
                FROM Product sc
                JOIN (SELECT StockCardId, MAX(SalePrice) AS SalePrice
                      FROM ProductChannelPrice
                      WHERE Channel = 5 AND IsActive = 1 AND SalePrice > 0
                      GROUP BY StockCardId) p ON p.StockCardId = sc.Id
                WHERE sc.WebPrice = 0;

                UPDATE Product SET WebPrice = StorePrice WHERE WebPrice = 0;

                UPDATE ProductChannelPrice SET SalePrice = 0 WHERE Channel = 1;
                DELETE FROM ProductChannelPrice WHERE Channel = 5;
                """);

            foreach (var table in PartyTables)
            {
                migrationBuilder.DropForeignKey(name: $"FK_{table}_PriceLists_PurchasePriceListId", table: table);
                migrationBuilder.DropForeignKey(name: $"FK_{table}_PriceLists_SalesPriceListId", table: table);
                migrationBuilder.DropIndex(name: $"IX_{table}_PurchasePriceListId", table: table);
                migrationBuilder.DropIndex(name: $"IX_{table}_SalesPriceListId", table: table);
                migrationBuilder.DropColumn(name: "PurchasePriceListId", table: table);
                migrationBuilder.DropColumn(name: "SalesPriceListId", table: table);
            }

            migrationBuilder.DropTable(name: "PriceListItems");
            migrationBuilder.DropTable(name: "StockCardPrices");
            migrationBuilder.DropTable(name: "PriceLists");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PriceLists",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: true),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceLists", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PriceLists_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PriceListItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PriceListId = table.Column<int>(type: "int", nullable: false),
                    StockCardId = table.Column<int>(type: "int", nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    DiscountRate = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceListItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PriceListItems_PriceLists_PriceListId",
                        column: x => x.PriceListId,
                        principalTable: "PriceLists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PriceListItems_Product_StockCardId",
                        column: x => x.StockCardId,
                        principalTable: "Product",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockCardPrices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    StockCardId = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    SupplierId = table.Column<int>(type: "int", nullable: true),
                    CustomerId = table.Column<int>(type: "int", nullable: true),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockCardPrices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StockCardPrices_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockCardPrices_Product_StockCardId",
                        column: x => x.StockCardId,
                        principalTable: "Product",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StockCardPrices_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(name: "IX_PriceLists_CompanyId_Code", table: "PriceLists", columns: ["CompanyId", "Code"], unique: true);
            migrationBuilder.CreateIndex(name: "IX_PriceLists_CompanyId_Kind_IsActive", table: "PriceLists", columns: ["CompanyId", "Kind", "IsActive"]);
            migrationBuilder.CreateIndex(name: "IX_PriceListItems_PriceListId_StockCardId", table: "PriceListItems", columns: ["PriceListId", "StockCardId"], unique: true);
            migrationBuilder.CreateIndex(name: "IX_PriceListItems_StockCardId", table: "PriceListItems", column: "StockCardId");
            migrationBuilder.CreateIndex(name: "IX_StockCardPrices_CustomerId", table: "StockCardPrices", column: "CustomerId");
            migrationBuilder.CreateIndex(name: "IX_StockCardPrices_StockCardId_Kind_ValidFrom", table: "StockCardPrices", columns: ["StockCardId", "Kind", "ValidFrom"]);
            migrationBuilder.CreateIndex(name: "IX_StockCardPrices_SupplierId", table: "StockCardPrices", column: "SupplierId");

            foreach (var table in PartyTables)
            {
                migrationBuilder.AddColumn<int>(name: "PurchasePriceListId", table: table, type: "int", nullable: true);
                migrationBuilder.AddColumn<int>(name: "SalesPriceListId", table: table, type: "int", nullable: true);
                migrationBuilder.CreateIndex(name: $"IX_{table}_PurchasePriceListId", table: table, column: "PurchasePriceListId");
                migrationBuilder.CreateIndex(name: $"IX_{table}_SalesPriceListId", table: table, column: "SalesPriceListId");
                migrationBuilder.AddForeignKey(
                    name: $"FK_{table}_PriceLists_PurchasePriceListId",
                    table: table,
                    column: "PurchasePriceListId",
                    principalTable: "PriceLists",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                migrationBuilder.AddForeignKey(
                    name: $"FK_{table}_PriceLists_SalesPriceListId",
                    table: table,
                    column: "SalesPriceListId",
                    principalTable: "PriceLists",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            }

            // Kartta tutulan mağaza fiyatı kanal satırına geri yazılır; web fiyatı vitrin listesinde kalır.
            migrationBuilder.Sql("""
                UPDATE p SET SalePrice = sc.StorePrice
                FROM ProductChannelPrice p
                JOIN Product sc ON sc.Id = p.StockCardId
                WHERE p.Channel = 1;
                """);

            migrationBuilder.DropColumn(name: "StorePrice", table: "Product");
            migrationBuilder.DropColumn(name: "WebPrice", table: "Product");
        }
    }
}
