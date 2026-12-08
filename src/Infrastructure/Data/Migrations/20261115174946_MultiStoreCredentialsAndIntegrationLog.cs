using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class MultiStoreCredentialsAndIntegrationLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MarketplaceCredential_Channel",
                table: "MarketplaceCredential");

            migrationBuilder.CreateTable(
                name: "IntegrationLog",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Channel = table.Column<int>(type: "int", nullable: false),
                    StoreName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    OperationType = table.Column<int>(type: "int", nullable: false),
                    IsSuccess = table.Column<bool>(type: "bit", nullable: false),
                    FriendlyMessage = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    TechnicalDetail = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IntegrationLog", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MarketplaceCredential_CompanyId_Channel",
                table: "MarketplaceCredential",
                columns: new[] { "CompanyId", "Channel" });

            migrationBuilder.CreateIndex(
                name: "IX_IntegrationLog_CompanyId_CreatedAt",
                table: "IntegrationLog",
                columns: new[] { "CompanyId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IntegrationLog");

            migrationBuilder.DropIndex(
                name: "IX_MarketplaceCredential_CompanyId_Channel",
                table: "MarketplaceCredential");

            migrationBuilder.CreateIndex(
                name: "IX_MarketplaceCredential_Channel",
                table: "MarketplaceCredential",
                column: "Channel",
                unique: true);
        }
    }
}
