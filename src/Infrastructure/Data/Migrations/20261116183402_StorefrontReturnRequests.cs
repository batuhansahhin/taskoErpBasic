using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class StorefrontReturnRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReturnRequestNote",
                table: "MarketplaceOrder",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ReturnRequested",
                table: "MarketplaceOrder",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReturnRequestedAt",
                table: "MarketplaceOrder",
                type: "datetimeoffset",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReturnRequestNote",
                table: "MarketplaceOrder");

            migrationBuilder.DropColumn(
                name: "ReturnRequested",
                table: "MarketplaceOrder");

            migrationBuilder.DropColumn(
                name: "ReturnRequestedAt",
                table: "MarketplaceOrder");
        }
    }
}
