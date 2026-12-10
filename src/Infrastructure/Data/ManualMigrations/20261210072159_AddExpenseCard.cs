using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.ManualMigrations
{
    /// <inheritdoc />
    public partial class AddExpenseCard : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ExpenseCardId",
                table: "FinanceDocumentLines",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "VatAmount",
                table: "FinanceDocumentLines",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "VatRate",
                table: "FinanceDocumentLines",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ExpenseCards",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AccountCategory = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    PurchaseVatRate = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseCards", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExpenseCards_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FinanceDocumentLines_ExpenseCardId",
                table: "FinanceDocumentLines",
                column: "ExpenseCardId");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseCards_CompanyId_Code",
                table: "ExpenseCards",
                columns: new[] { "CompanyId", "Code" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_FinanceDocumentLines_ExpenseCards_ExpenseCardId",
                table: "FinanceDocumentLines",
                column: "ExpenseCardId",
                principalTable: "ExpenseCards",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FinanceDocumentLines_ExpenseCards_ExpenseCardId",
                table: "FinanceDocumentLines");

            migrationBuilder.DropTable(
                name: "ExpenseCards");

            migrationBuilder.DropIndex(
                name: "IX_FinanceDocumentLines_ExpenseCardId",
                table: "FinanceDocumentLines");

            migrationBuilder.DropColumn(
                name: "ExpenseCardId",
                table: "FinanceDocumentLines");

            migrationBuilder.DropColumn(
                name: "VatAmount",
                table: "FinanceDocumentLines");

            migrationBuilder.DropColumn(
                name: "VatRate",
                table: "FinanceDocumentLines");
        }
    }
}
