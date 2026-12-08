using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <summary>
    /// Sprint 1.6: B2C API anahtarı düz metin yerine SHA-256 özeti + son 4 karakter olarak saklanır.
    /// Mevcut anahtarlar kopmadan özetlenir (anahtar ASCII hex olduğundan varchar özeti UTF-8 ile aynıdır).
    /// </summary>
    public partial class HashB2CIntegrationApiKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApiKeyHash",
                table: "B2CIntegrationConfigs",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ApiKeyLast4",
                table: "B2CIntegrationConfigs",
                type: "nvarchar(4)",
                maxLength: 4,
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE B2CIntegrationConfigs
                SET ApiKeyHash = CONVERT(varchar(64), HASHBYTES('SHA2_256', CAST(ApiKey AS varchar(128))), 2),
                    ApiKeyLast4 = RIGHT(ApiKey, 4)
                WHERE ApiKey IS NOT NULL AND LEN(ApiKey) > 0;
                """);

            migrationBuilder.DropIndex(
                name: "IX_B2CIntegrationConfigs_ApiKey",
                table: "B2CIntegrationConfigs");

            migrationBuilder.DropColumn(
                name: "ApiKey",
                table: "B2CIntegrationConfigs");

            migrationBuilder.CreateIndex(
                name: "IX_B2CIntegrationConfigs_ApiKeyHash",
                table: "B2CIntegrationConfigs",
                column: "ApiKeyHash");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Özetten düz anahtar geri üretilemez; geri dönüşte anahtar panelden yenilenmelidir.
            migrationBuilder.DropIndex(
                name: "IX_B2CIntegrationConfigs_ApiKeyHash",
                table: "B2CIntegrationConfigs");

            migrationBuilder.DropColumn(
                name: "ApiKeyHash",
                table: "B2CIntegrationConfigs");

            migrationBuilder.DropColumn(
                name: "ApiKeyLast4",
                table: "B2CIntegrationConfigs");

            migrationBuilder.AddColumn<string>(
                name: "ApiKey",
                table: "B2CIntegrationConfigs",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_B2CIntegrationConfigs_ApiKey",
                table: "B2CIntegrationConfigs",
                column: "ApiKey");
        }
    }
}
