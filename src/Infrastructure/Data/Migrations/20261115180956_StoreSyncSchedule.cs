using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class StoreSyncSchedule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "NextSyncAt",
                table: "MarketplaceCredential",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SyncIntervalMinutes",
                table: "MarketplaceCredential",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<int>(
                name: "MarketplaceCredentialId",
                table: "IntegrationLog",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MarketplaceCredential_IsActive_NextSyncAt",
                table: "MarketplaceCredential",
                columns: new[] { "IsActive", "NextSyncAt" });

            migrationBuilder.CreateIndex(
                name: "IX_IntegrationLog_MarketplaceCredentialId",
                table: "IntegrationLog",
                column: "MarketplaceCredentialId");

            migrationBuilder.AddForeignKey(
                name: "FK_IntegrationLog_MarketplaceCredential_MarketplaceCredentialId",
                table: "IntegrationLog",
                column: "MarketplaceCredentialId",
                principalTable: "MarketplaceCredential",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.Sql("UPDATE MarketplaceCredential SET NextSyncAt = SYSUTCDATETIME() WHERE IsActive = 1 AND NextSyncAt IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_IntegrationLog_MarketplaceCredential_MarketplaceCredentialId",
                table: "IntegrationLog");

            migrationBuilder.DropIndex(
                name: "IX_MarketplaceCredential_IsActive_NextSyncAt",
                table: "MarketplaceCredential");

            migrationBuilder.DropIndex(
                name: "IX_IntegrationLog_MarketplaceCredentialId",
                table: "IntegrationLog");

            migrationBuilder.DropColumn(
                name: "NextSyncAt",
                table: "MarketplaceCredential");

            migrationBuilder.DropColumn(
                name: "SyncIntervalMinutes",
                table: "MarketplaceCredential");

            migrationBuilder.DropColumn(
                name: "MarketplaceCredentialId",
                table: "IntegrationLog");
        }
    }
}
