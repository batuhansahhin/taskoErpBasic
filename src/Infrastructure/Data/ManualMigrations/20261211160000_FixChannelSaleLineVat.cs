using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Tasko.Infrastructure.Data.Migrations
{
    /// <summary>
    /// Yalnız veri düzeltmesi (model değişmez; Designer ve snapshot yoktur). Vitrin/pazaryeri satış belgesi
    /// (<c>MarketplaceSale</c> = 6) satırları KDV oranı 0 ile kaydediliyordu. Oran kanal fiyatından, vitrinde ve kanal fiyatı
    /// yoksa ürün kartının satış KDV'sinden yazılır; bu satışlara bağlı iade fişi (<c>ReturnIn</c> = 3) satırları satış
    /// satırının oranını alır. KDV tutarı KDV dahil satır tutarından yeniden hesaplanır. Yalnız oranı 0 olan satırlar
    /// değişir, tekrar çalışması bir şey değiştirmez; stok, maliyet ve cari tutarlarına dokunmaz.
    /// </summary>
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261211160000_FixChannelSaleLineVat")]
    public class FixChannelSaleLineVat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (!migrationBuilder.IsSqlServer())
            {
                return;
            }

            migrationBuilder.Sql("""
                UPDATE l
                SET l.VatRate = r.Rate,
                    l.VatAmount = ROUND(ROUND(l.Quantity * l.UnitPrice, 2) * r.Rate / (100 + r.Rate), 2)
                FROM StockDocumentLines l
                JOIN StockDocuments d ON d.Id = l.StockDocumentId
                JOIN Product p ON p.Id = l.StockCardId
                OUTER APPLY (SELECT TOP 1 o.Channel FROM MarketplaceOrder o WHERE o.StockDocumentId = d.Id ORDER BY o.Id) o
                OUTER APPLY (
                    SELECT TOP 1 cp.VatRate FROM ProductChannelPrice cp
                    WHERE cp.StockCardId = l.StockCardId AND cp.Channel = o.Channel AND o.Channel <> 5 AND cp.VatRate > 0
                    ORDER BY cp.Id) cp
                CROSS APPLY (SELECT COALESCE(cp.VatRate, p.SalesVatRate) AS Rate) r
                WHERE d.DocumentType = 6 AND l.VatRate = 0 AND r.Rate > 0;
                """);

            migrationBuilder.Sql("""
                UPDATE l
                SET l.VatRate = s.VatRate,
                    l.VatAmount = ROUND(ROUND(l.Quantity * l.UnitPrice, 2) * s.VatRate / (100 + s.VatRate), 2)
                FROM StockDocumentLines l
                JOIN StockDocuments d ON d.Id = l.StockDocumentId
                JOIN StockDocuments sd ON sd.Id = d.SourceDocumentId
                CROSS APPLY (
                    SELECT TOP 1 sl.VatRate FROM StockDocumentLines sl
                    WHERE sl.StockDocumentId = sd.Id AND sl.StockCardId = l.StockCardId
                    ORDER BY sl.Id) s
                WHERE d.DocumentType = 3 AND sd.DocumentType = 6 AND l.VatRate = 0 AND s.VatRate > 0;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Eski 0 oranı yanlıştı; geri yazılmaz.
        }
    }
}
