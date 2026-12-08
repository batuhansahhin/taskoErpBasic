using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class MarketplaceSale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MarketplaceOrder",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    OrderNumber = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Channel = table.Column<int>(type: "int", nullable: false),
                    OrderDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CustomerName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    City = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    District = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    CargoTrackingCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    StockDocumentId = table.Column<int>(type: "int", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarketplaceOrder", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MarketplaceOrder_StockDocuments_StockDocumentId",
                        column: x => x.StockDocumentId,
                        principalTable: "StockDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MarketplaceProductMapping",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    Channel = table.Column<int>(type: "int", nullable: false),
                    ExternalSku = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ExternalBarcode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    LastSyncedQuantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    LastSyncAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SyncStatus = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarketplaceProductMapping", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MarketplaceProductMapping_Product_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Product",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MarketplaceOrderLine",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MarketplaceOrderId = table.Column<int>(type: "int", nullable: false),
                    StockCardId = table.Column<int>(type: "int", nullable: false),
                    ExternalBarcode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarketplaceOrderLine", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MarketplaceOrderLine_MarketplaceOrder_MarketplaceOrderId",
                        column: x => x.MarketplaceOrderId,
                        principalTable: "MarketplaceOrder",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MarketplaceOrderLine_Product_StockCardId",
                        column: x => x.StockCardId,
                        principalTable: "Product",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MarketplaceOrder_CompanyId_Channel_OrderNumber",
                table: "MarketplaceOrder",
                columns: new[] { "CompanyId", "Channel", "OrderNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MarketplaceOrder_StockDocumentId",
                table: "MarketplaceOrder",
                column: "StockDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_MarketplaceOrderLine_MarketplaceOrderId",
                table: "MarketplaceOrderLine",
                column: "MarketplaceOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_MarketplaceOrderLine_StockCardId",
                table: "MarketplaceOrderLine",
                column: "StockCardId");

            migrationBuilder.CreateIndex(
                name: "IX_MarketplaceProductMapping_Channel_ExternalBarcode",
                table: "MarketplaceProductMapping",
                columns: new[] { "Channel", "ExternalBarcode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MarketplaceProductMapping_CompanyId_ProductId_Channel",
                table: "MarketplaceProductMapping",
                columns: new[] { "CompanyId", "ProductId", "Channel" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MarketplaceProductMapping_ProductId",
                table: "MarketplaceProductMapping",
                column: "ProductId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MarketplaceOrderLine");

            migrationBuilder.DropTable(
                name: "MarketplaceProductMapping");

            migrationBuilder.DropTable(
                name: "MarketplaceOrder");
        }
    }
}
