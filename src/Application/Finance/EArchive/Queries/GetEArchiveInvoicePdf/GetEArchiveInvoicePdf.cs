using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;

namespace Tasko.Application.Finance.EArchive.Queries.GetEArchiveInvoicePdf;

/// <summary>
/// Anahtarlı fatura linki: vitrin müşterisi ve pazaryeri oturum açmadan açar. Anahtar 256 bit rastgeledir; tahmin
/// edilemez. Fatura iptal edilince anahtar ve dosya silinir, link 404 döner.
/// </summary>
public record GetEArchiveInvoicePdfQuery(string Token) : IRequest<EArchiveInvoicePdf?>;

public sealed record EArchiveInvoicePdf(Stream Content, string FileName);

public class GetEArchiveInvoicePdfQueryHandler : IRequestHandler<GetEArchiveInvoicePdfQuery, EArchiveInvoicePdf?>
{
    private readonly IApplicationDbContext _context;
    private readonly IInvoiceFileStore _files;

    public GetEArchiveInvoicePdfQueryHandler(IApplicationDbContext context, IInvoiceFileStore files)
    {
        _context = context;
        _files = files;
    }

    public async Task<EArchiveInvoicePdf?> Handle(GetEArchiveInvoicePdfQuery request, CancellationToken cancellationToken)
    {
        var token = request.Token?.Trim().ToLowerInvariant() ?? string.Empty;
        if (token.Length != 64 || !token.All(char.IsAsciiHexDigit))
        {
            return null;
        }

        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var invoice = await _context.StockDocuments.AsNoTracking()
            .Where(item => item.CompanyId == companyId && item.IsInvoiced && item.InvoicePdfToken == token)
            .Select(item => new { item.InvoiceNo })
            .SingleOrDefaultAsync(cancellationToken);
        if (invoice is null)
        {
            return null;
        }

        var content = await _files.OpenAsync(companyId, token, cancellationToken);
        return content is null ? null : new EArchiveInvoicePdf(content, $"{invoice.InvoiceNo}.pdf");
    }
}
