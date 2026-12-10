using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.ManualMigrations
{
    /// <inheritdoc />
    public partial class AddFinanceDocument : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FinanceDocumentId",
                table: "SupplierLedgerEntries",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FinanceDocumentId",
                table: "CustomerLedgerEntries",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FinanceDocuments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    DocumentType = table.Column<int>(type: "int", nullable: false),
                    DocumentNo = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DocumentDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    PostedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinanceDocuments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinanceDocuments_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FinanceDocumentLines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FinanceDocumentId = table.Column<int>(type: "int", nullable: false),
                    AccountKind = table.Column<int>(type: "int", nullable: false),
                    IsHeader = table.Column<bool>(type: "bit", nullable: false),
                    CustomerId = table.Column<int>(type: "int", nullable: true),
                    SupplierId = table.Column<int>(type: "int", nullable: true),
                    CashAccountId = table.Column<int>(type: "int", nullable: true),
                    BankAccountId = table.Column<int>(type: "int", nullable: true),
                    Debit = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Credit = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinanceDocumentLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FinanceDocumentLines_BankAccounts_BankAccountId",
                        column: x => x.BankAccountId,
                        principalTable: "BankAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinanceDocumentLines_CashAccounts_CashAccountId",
                        column: x => x.CashAccountId,
                        principalTable: "CashAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinanceDocumentLines_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FinanceDocumentLines_FinanceDocuments_FinanceDocumentId",
                        column: x => x.FinanceDocumentId,
                        principalTable: "FinanceDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FinanceDocumentLines_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierLedgerEntries_FinanceDocumentId",
                table: "SupplierLedgerEntries",
                column: "FinanceDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerLedgerEntries_FinanceDocumentId",
                table: "CustomerLedgerEntries",
                column: "FinanceDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDocumentLines_BankAccountId",
                table: "FinanceDocumentLines",
                column: "BankAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDocumentLines_CashAccountId",
                table: "FinanceDocumentLines",
                column: "CashAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDocumentLines_CustomerId",
                table: "FinanceDocumentLines",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDocumentLines_FinanceDocumentId",
                table: "FinanceDocumentLines",
                column: "FinanceDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDocumentLines_SupplierId",
                table: "FinanceDocumentLines",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDocuments_CompanyId_DocumentDate",
                table: "FinanceDocuments",
                columns: new[] { "CompanyId", "DocumentDate" });

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDocuments_CompanyId_DocumentType_DocumentNo",
                table: "FinanceDocuments",
                columns: new[] { "CompanyId", "DocumentType", "DocumentNo" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_CustomerLedgerEntries_FinanceDocuments_FinanceDocumentId",
                table: "CustomerLedgerEntries",
                column: "FinanceDocumentId",
                principalTable: "FinanceDocuments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierLedgerEntries_FinanceDocuments_FinanceDocumentId",
                table: "SupplierLedgerEntries",
                column: "FinanceDocumentId",
                principalTable: "FinanceDocuments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CustomerLedgerEntries_FinanceDocuments_FinanceDocumentId",
                table: "CustomerLedgerEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplierLedgerEntries_FinanceDocuments_FinanceDocumentId",
                table: "SupplierLedgerEntries");

            migrationBuilder.DropTable(
                name: "FinanceDocumentLines");

            migrationBuilder.DropTable(
                name: "FinanceDocuments");

            migrationBuilder.DropIndex(
                name: "IX_SupplierLedgerEntries_FinanceDocumentId",
                table: "SupplierLedgerEntries");

            migrationBuilder.DropIndex(
                name: "IX_CustomerLedgerEntries_FinanceDocumentId",
                table: "CustomerLedgerEntries");

            migrationBuilder.DropColumn(
                name: "FinanceDocumentId",
                table: "SupplierLedgerEntries");

            migrationBuilder.DropColumn(
                name: "FinanceDocumentId",
                table: "CustomerLedgerEntries");
        }
    }
}
