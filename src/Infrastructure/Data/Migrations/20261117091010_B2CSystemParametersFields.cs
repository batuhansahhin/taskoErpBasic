using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class B2CSystemParametersFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllowCustomerCancelBeforeShipment",
                table: "B2CIntegrationConfigs",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "HideUncategorizedProducts",
                table: "B2CIntegrationConfigs",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "SafetyStockBuffer",
                table: "B2CIntegrationConfigs",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "UnpaidWireTransferCancelHours",
                table: "B2CIntegrationConfigs",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "UnpublishWhenOutOfStock",
                table: "B2CIntegrationConfigs",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "UseStorePriceWhenB2CPriceZero",
                table: "B2CIntegrationConfigs",
                type: "bit",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AllowCustomerCancelBeforeShipment",
                table: "B2CIntegrationConfigs");

            migrationBuilder.DropColumn(
                name: "HideUncategorizedProducts",
                table: "B2CIntegrationConfigs");

            migrationBuilder.DropColumn(
                name: "SafetyStockBuffer",
                table: "B2CIntegrationConfigs");

            migrationBuilder.DropColumn(
                name: "UnpaidWireTransferCancelHours",
                table: "B2CIntegrationConfigs");

            migrationBuilder.DropColumn(
                name: "UnpublishWhenOutOfStock",
                table: "B2CIntegrationConfigs");

            migrationBuilder.DropColumn(
                name: "UseStorePriceWhenB2CPriceZero",
                table: "B2CIntegrationConfigs");
        }
    }
}
