using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class StorefrontCustomerAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "StorefrontCustomerId",
                table: "MarketplaceOrder",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StorefrontCustomer",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    PasswordHash = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    TaxId = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    TaxOffice = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    CompanyTitle = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StorefrontCustomer", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StorefrontCustomer_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StorefrontCustomerAddress",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    RecipientName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Phone = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    City = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    District = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    FullAddress = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StorefrontCustomerAddress", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StorefrontCustomerAddress_StorefrontCustomer_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "StorefrontCustomer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MarketplaceOrder_StorefrontCustomerId",
                table: "MarketplaceOrder",
                column: "StorefrontCustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_StorefrontCustomer_CompanyId_Email",
                table: "StorefrontCustomer",
                columns: new[] { "CompanyId", "Email" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StorefrontCustomerAddress_CustomerId",
                table: "StorefrontCustomerAddress",
                column: "CustomerId");

            migrationBuilder.AddForeignKey(
                name: "FK_MarketplaceOrder_StorefrontCustomer_StorefrontCustomerId",
                table: "MarketplaceOrder",
                column: "StorefrontCustomerId",
                principalTable: "StorefrontCustomer",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MarketplaceOrder_StorefrontCustomer_StorefrontCustomerId",
                table: "MarketplaceOrder");

            migrationBuilder.DropTable(
                name: "StorefrontCustomerAddress");

            migrationBuilder.DropTable(
                name: "StorefrontCustomer");

            migrationBuilder.DropIndex(
                name: "IX_MarketplaceOrder_StorefrontCustomerId",
                table: "MarketplaceOrder");

            migrationBuilder.DropColumn(
                name: "StorefrontCustomerId",
                table: "MarketplaceOrder");
        }
    }
}
