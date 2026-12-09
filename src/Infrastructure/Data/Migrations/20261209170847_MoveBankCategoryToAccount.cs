using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class MoveBankCategoryToAccount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Banks_CardCategories_CardCategoryId",
                table: "Banks");

            migrationBuilder.DropIndex(
                name: "IX_Banks_CardCategoryId",
                table: "Banks");

            migrationBuilder.DropColumn(
                name: "CardCategoryId",
                table: "Banks");

            migrationBuilder.DropColumn(
                name: "AccountCategory",
                table: "BankAccounts");

            migrationBuilder.AddColumn<int>(
                name: "CardCategoryId",
                table: "BankAccounts",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankAccounts_CardCategoryId",
                table: "BankAccounts",
                column: "CardCategoryId");

            migrationBuilder.AddForeignKey(
                name: "FK_BankAccounts_CardCategories_CardCategoryId",
                table: "BankAccounts",
                column: "CardCategoryId",
                principalTable: "CardCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BankAccounts_CardCategories_CardCategoryId",
                table: "BankAccounts");

            migrationBuilder.DropIndex(
                name: "IX_BankAccounts_CardCategoryId",
                table: "BankAccounts");

            migrationBuilder.DropColumn(
                name: "CardCategoryId",
                table: "BankAccounts");

            migrationBuilder.AddColumn<int>(
                name: "CardCategoryId",
                table: "Banks",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "AccountCategory",
                table: "BankAccounts",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "102.01");

            migrationBuilder.CreateIndex(
                name: "IX_Banks_CardCategoryId",
                table: "Banks",
                column: "CardCategoryId");

            migrationBuilder.AddForeignKey(
                name: "FK_Banks_CardCategories_CardCategoryId",
                table: "Banks",
                column: "CardCategoryId",
                principalTable: "CardCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
