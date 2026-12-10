using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.ManualMigrations
{
    /// <inheritdoc />
    public partial class AddB2CChannelSale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SaleRecordedAt",
                table: "MarketplaceOrder",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "B2CCollectionBankAccountId",
                table: "Companies",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Companies_B2CCollectionBankAccountId",
                table: "Companies",
                column: "B2CCollectionBankAccountId");

            migrationBuilder.AddForeignKey(
                name: "FK_Companies_BankAccounts_B2CCollectionBankAccountId",
                table: "Companies",
                column: "B2CCollectionBankAccountId",
                principalTable: "BankAccounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Companies_BankAccounts_B2CCollectionBankAccountId",
                table: "Companies");

            migrationBuilder.DropIndex(
                name: "IX_Companies_B2CCollectionBankAccountId",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "SaleRecordedAt",
                table: "MarketplaceOrder");

            migrationBuilder.DropColumn(
                name: "B2CCollectionBankAccountId",
                table: "Companies");
        }
    }
}
