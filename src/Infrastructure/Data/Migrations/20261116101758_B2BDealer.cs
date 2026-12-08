using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class B2BDealer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DealerLoginCode",
                table: "Customers",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DealerPasswordHash",
                table: "Customers",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsB2BDealer",
                table: "Customers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_Customers_DealerLoginCode",
                table: "Customers",
                column: "DealerLoginCode",
                unique: true,
                filter: "[DealerLoginCode] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Customers_DealerLoginCode",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "DealerLoginCode",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "DealerPasswordHash",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "IsB2BDealer",
                table: "Customers");
        }
    }
}
