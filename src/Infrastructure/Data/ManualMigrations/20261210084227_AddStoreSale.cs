using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.ManualMigrations
{
    /// <inheritdoc />
    public partial class AddStoreSale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BankAccountId",
                table: "StockDocumentPayment",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CashAccountId",
                table: "StockDocumentPayment",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsService",
                table: "StockDocumentLines",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "VatAmount",
                table: "StockDocumentLines",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "VatRate",
                table: "StockDocumentLines",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "SourceStockDocumentId",
                table: "FinanceDocuments",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsRetailDefault",
                table: "Customers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_StockDocumentPayment_BankAccountId",
                table: "StockDocumentPayment",
                column: "BankAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_StockDocumentPayment_CashAccountId",
                table: "StockDocumentPayment",
                column: "CashAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDocuments_SourceStockDocumentId",
                table: "FinanceDocuments",
                column: "SourceStockDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_Customer_CompanyId_RetailDefault",
                table: "Customers",
                column: "CompanyId",
                unique: true,
                filter: "[IsRetailDefault] = 1");

            migrationBuilder.AddForeignKey(
                name: "FK_FinanceDocuments_StockDocuments_SourceStockDocumentId",
                table: "FinanceDocuments",
                column: "SourceStockDocumentId",
                principalTable: "StockDocuments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockDocumentPayment_BankAccounts_BankAccountId",
                table: "StockDocumentPayment",
                column: "BankAccountId",
                principalTable: "BankAccounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockDocumentPayment_CashAccounts_CashAccountId",
                table: "StockDocumentPayment",
                column: "CashAccountId",
                principalTable: "CashAccounts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FinanceDocuments_StockDocuments_SourceStockDocumentId",
                table: "FinanceDocuments");

            migrationBuilder.DropForeignKey(
                name: "FK_StockDocumentPayment_BankAccounts_BankAccountId",
                table: "StockDocumentPayment");

            migrationBuilder.DropForeignKey(
                name: "FK_StockDocumentPayment_CashAccounts_CashAccountId",
                table: "StockDocumentPayment");

            migrationBuilder.DropIndex(
                name: "IX_StockDocumentPayment_BankAccountId",
                table: "StockDocumentPayment");

            migrationBuilder.DropIndex(
                name: "IX_StockDocumentPayment_CashAccountId",
                table: "StockDocumentPayment");

            migrationBuilder.DropIndex(
                name: "IX_FinanceDocuments_SourceStockDocumentId",
                table: "FinanceDocuments");

            migrationBuilder.DropIndex(
                name: "IX_Customer_CompanyId_RetailDefault",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "BankAccountId",
                table: "StockDocumentPayment");

            migrationBuilder.DropColumn(
                name: "CashAccountId",
                table: "StockDocumentPayment");

            migrationBuilder.DropColumn(
                name: "IsService",
                table: "StockDocumentLines");

            migrationBuilder.DropColumn(
                name: "VatAmount",
                table: "StockDocumentLines");

            migrationBuilder.DropColumn(
                name: "VatRate",
                table: "StockDocumentLines");

            migrationBuilder.DropColumn(
                name: "SourceStockDocumentId",
                table: "FinanceDocuments");

            migrationBuilder.DropColumn(
                name: "IsRetailDefault",
                table: "Customers");
        }
    }
}
