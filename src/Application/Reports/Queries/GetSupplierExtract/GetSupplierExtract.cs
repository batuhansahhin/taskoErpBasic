using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Reports.Queries.GetSupplierExtract;

[Authorize(Roles = RoleSets.Finance)]
public record GetSupplierExtractQuery : IRequest<SupplierExtractDto>
{
    public int SupplierId { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }
}

public class GetSupplierExtractQueryValidator : AbstractValidator<GetSupplierExtractQuery>
{
    public GetSupplierExtractQueryValidator()
    {
        RuleFor(query => query.SupplierId).GreaterThan(0).WithMessage("Tedarikçi seçin.");
        RuleFor(query => query).Must(query => query.From is null || query.To is null || query.From <= query.To)
            .WithMessage("Başlangıç tarihi bitişten sonra olamaz.");
    }
}

public class SupplierExtractDto
{
    public int SupplierId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public decimal OpeningBalance { get; init; }

    public decimal ClosingBalance { get; init; }

    public IReadOnlyList<SupplierExtractLineDto> Lines { get; init; } = [];
}

public class SupplierExtractLineDto
{
    public DateOnly TransactionDate { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    public SupplierLedgerEntryType EntryType { get; init; }

    public string EntryTitle { get; init; } = string.Empty;

    public decimal Debit { get; init; }

    public decimal Credit { get; init; }

    public decimal Balance { get; init; }
}

public class GetSupplierExtractQueryHandler : IRequestHandler<GetSupplierExtractQuery, SupplierExtractDto>
{
    private readonly IApplicationDbContext _context;

    public GetSupplierExtractQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<SupplierExtractDto> Handle(GetSupplierExtractQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var supplier = await _context.Suppliers.AsNoTracking()
            .Where(item => item.Id == request.SupplierId && item.CompanyId == companyId)
            .Select(item => new { item.Id, item.Code, item.Name })
            .SingleOrDefaultAsync(cancellationToken);
        Guard.Against.NotFound(request.SupplierId, supplier);

        var entries = await _context.SupplierLedgerEntries.AsNoTracking()
            .Where(entry => entry.CompanyId == companyId && entry.SupplierId == supplier.Id)
            .OrderBy(entry => entry.TransactionDate)
            .ThenBy(entry => entry.Id)
            .Select(entry => new
            {
                entry.TransactionDate,
                entry.DocumentNo,
                entry.EntryType,
                entry.Amount,
                StockType = entry.StockDocument != null ? (StockDocumentType?)entry.StockDocument.DocumentType : null,
                FinanceType = entry.FinanceDocument != null ? (FinanceDocumentType?)entry.FinanceDocument.DocumentType : null
            })
            .ToListAsync(cancellationToken);

        var opening = request.From is DateOnly from
            ? entries.Where(entry => entry.TransactionDate < from).Sum(entry => entry.Amount)
            : 0m;
        var window = entries.Where(entry =>
            (request.From is null || entry.TransactionDate >= request.From)
            && (request.To is null || entry.TransactionDate <= request.To));

        var balance = opening;
        var lines = new List<SupplierExtractLineDto>();
        foreach (var entry in window)
        {
            balance += entry.Amount;
            lines.Add(new SupplierExtractLineDto
            {
                TransactionDate = entry.TransactionDate,
                DocumentNo = entry.DocumentNo ?? string.Empty,
                EntryType = entry.EntryType,
                EntryTitle = LedgerEntryTitles.For(entry.StockType, entry.FinanceType, Title(entry.EntryType)),
                Debit = entry.Amount > 0 ? entry.Amount : 0m,
                Credit = entry.Amount < 0 ? -entry.Amount : 0m,
                Balance = balance
            });
        }

        return new SupplierExtractDto
        {
            SupplierId = supplier.Id,
            Code = supplier.Code,
            Name = supplier.Name,
            OpeningBalance = opening,
            ClosingBalance = balance,
            Lines = lines
        };
    }

    private static string Title(SupplierLedgerEntryType type) => type switch
    {
        SupplierLedgerEntryType.PurchasePayable => "Alım borcu",
        SupplierLedgerEntryType.Payment => "Ödeme",
        SupplierLedgerEntryType.OpeningBalance => "Devir",
        SupplierLedgerEntryType.FinanceDocument => "Finans fişi",
        _ => type.ToString()
    };
}
