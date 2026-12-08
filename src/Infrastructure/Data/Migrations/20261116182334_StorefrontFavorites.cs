using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class StorefrontFavorites : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StorefrontFavorite",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    StockCardId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StorefrontFavorite", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StorefrontFavorite_Product_StockCardId",
                        column: x => x.StockCardId,
                        principalTable: "Product",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StorefrontFavorite_StorefrontCustomer_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "StorefrontCustomer",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StorefrontFavorite_CustomerId_StockCardId",
                table: "StorefrontFavorite",
                columns: new[] { "CustomerId", "StockCardId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StorefrontFavorite_StockCardId",
                table: "StorefrontFavorite",
                column: "StockCardId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StorefrontFavorite");
        }
    }
}
