using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class B2CIsolatedStorefrontTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "B2CCategorySettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CategoryId = table.Column<int>(type: "int", nullable: false),
                    IsVisibleOnB2C = table.Column<bool>(type: "bit", nullable: false),
                    B2CDisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    MenuOrder = table.Column<int>(type: "int", nullable: false, defaultValue: 100),
                    CoverImageUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ShowAsCollectionBubble = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_B2CCategorySettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_B2CCategorySettings_ProductCategory_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "ProductCategory",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "B2CIntegrationConfigs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    IsStorefrontActive = table.Column<bool>(type: "bit", nullable: false),
                    ApiKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    WebhookUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AutoSyncNewProducts = table.Column<bool>(type: "bit", nullable: false),
                    SyncIntervalMinutes = table.Column<int>(type: "int", nullable: false, defaultValue: 60),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_B2CIntegrationConfigs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_B2CIntegrationConfigs_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "B2CIntegrationLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Operation = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    AffectedRecords = table.Column<int>(type: "int", nullable: false),
                    IsSuccess = table.Column<bool>(type: "bit", nullable: false),
                    Detail = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_B2CIntegrationLogs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "B2CProductListings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    ExternalSku = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IsPublished = table.Column<bool>(type: "bit", nullable: false),
                    B2CPrice = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    CompareAtPrice = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    IsFeatured = table.Column<bool>(type: "bit", nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false, defaultValue: 100),
                    CustomTitle = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SyncSource = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    LastSyncedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_B2CProductListings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_B2CProductListings_Product_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Product",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_B2CCategorySettings_CategoryId",
                table: "B2CCategorySettings",
                column: "CategoryId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_B2CIntegrationConfigs_ApiKey",
                table: "B2CIntegrationConfigs",
                column: "ApiKey");

            migrationBuilder.CreateIndex(
                name: "IX_B2CIntegrationConfigs_CompanyId",
                table: "B2CIntegrationConfigs",
                column: "CompanyId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_B2CIntegrationLogs_CompanyId_CreatedAt",
                table: "B2CIntegrationLogs",
                columns: new[] { "CompanyId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_B2CProductListings_IsPublished",
                table: "B2CProductListings",
                column: "IsPublished");

            migrationBuilder.CreateIndex(
                name: "IX_B2CProductListings_ProductId",
                table: "B2CProductListings",
                column: "ProductId",
                unique: true);

            migrationBuilder.Sql("""
                INSERT INTO B2CProductListings (ProductId, ExternalSku, IsPublished, B2CPrice, CompareAtPrice, IsFeatured, DisplayOrder, CustomTitle, SyncSource, LastSyncedAt)
                SELECT
                    p.Id,
                    COALESCE(NULLIF(p.Barcode, ''), p.Code),
                    p.IsPublishedOnB2C,
                    COALESCE(b2c.SalePrice, 0),
                    CASE WHEN store.SalePrice IS NOT NULL AND b2c.SalePrice IS NOT NULL AND store.SalePrice > b2c.SalePrice THEN store.SalePrice ELSE NULL END,
                    p.IsFeaturedOnB2C,
                    p.B2CDisplayOrder,
                    NULL,
                    N'SyncJob',
                    SYSUTCDATETIME()
                FROM Product p
                LEFT JOIN ProductChannelPrice b2c ON b2c.StockCardId = p.Id AND b2c.Channel = 5 AND b2c.IsActive = 1
                LEFT JOIN ProductChannelPrice store ON store.StockCardId = p.Id AND store.Channel = 1 AND store.IsActive = 1
                WHERE NOT EXISTS (SELECT 1 FROM B2CProductListings l WHERE l.ProductId = p.Id);

                INSERT INTO B2CCategorySettings (CategoryId, IsVisibleOnB2C, B2CDisplayName, MenuOrder, CoverImageUrl, ShowAsCollectionBubble)
                SELECT
                    c.Id,
                    c.IsVisibleOnB2C,
                    c.CollectionBadge,
                    c.B2CMenuOrder,
                    NULL,
                    CASE WHEN c.CollectionBadge IS NULL OR LTRIM(RTRIM(c.CollectionBadge)) = '' THEN 0 ELSE 1 END
                FROM ProductCategory c
                WHERE NOT EXISTS (SELECT 1 FROM B2CCategorySettings s WHERE s.CategoryId = c.Id);

                INSERT INTO B2CIntegrationConfigs (CompanyId, IsStorefrontActive, ApiKey, WebhookUrl, AutoSyncNewProducts, SyncIntervalMinutes, UpdatedAt)
                SELECT c.Id, 1, NULL, NULL, 1, 60, SYSUTCDATETIME()
                FROM Companies c
                WHERE NOT EXISTS (SELECT 1 FROM B2CIntegrationConfigs cfg WHERE cfg.CompanyId = c.Id);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "B2CCategorySettings");

            migrationBuilder.DropTable(
                name: "B2CIntegrationConfigs");

            migrationBuilder.DropTable(
                name: "B2CIntegrationLogs");

            migrationBuilder.DropTable(
                name: "B2CProductListings");
        }
    }
}
