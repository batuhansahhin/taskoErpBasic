using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.ManualMigrations
{
    /// <inheritdoc />
    public partial class AddB2CDeliveryAndCarriers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CarrierId",
                table: "MarketplaceOrder",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DeliveryMethod",
                table: "MarketplaceOrder",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<bool>(
                name: "B2CStorePickupEnabled",
                table: "Companies",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "Carrier",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    TrackingUrlTemplate = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Carrier", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MarketplaceOrder_CarrierId",
                table: "MarketplaceOrder",
                column: "CarrierId");

            migrationBuilder.CreateIndex(
                name: "IX_Carrier_CompanyId_Name",
                table: "Carrier",
                columns: new[] { "CompanyId", "Name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_MarketplaceOrder_Carrier_CarrierId",
                table: "MarketplaceOrder",
                column: "CarrierId",
                principalTable: "Carrier",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MarketplaceOrder_Carrier_CarrierId",
                table: "MarketplaceOrder");

            migrationBuilder.DropTable(
                name: "Carrier");

            migrationBuilder.DropIndex(
                name: "IX_MarketplaceOrder_CarrierId",
                table: "MarketplaceOrder");

            migrationBuilder.DropColumn(
                name: "CarrierId",
                table: "MarketplaceOrder");

            migrationBuilder.DropColumn(
                name: "DeliveryMethod",
                table: "MarketplaceOrder");

            migrationBuilder.DropColumn(
                name: "B2CStorePickupEnabled",
                table: "Companies");
        }
    }
}
