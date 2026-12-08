using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <summary>
    /// Sprint 2.7: POS kapsam dışı. Eski PosOnly (2) kampanyaları hiçbir kanalda uygulanmıyordu;
    /// davranış değişmeden görünür kalmaları için pasif B2C kampanyasına çevrilir.
    /// </summary>
    public partial class RetirePosCampaignScope : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE Campaign SET ChannelScope = 1, IsActive = 0 WHERE ChannelScope = 2;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Hangi kayıtların eski PosOnly olduğu saklanmaz; geri dönüşte veri değişmez.
        }
    }
}
