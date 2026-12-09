using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Parties;
using Tasko.Application.Parties.Suppliers;
using Tasko.Domain.Enums;

namespace Tasko.Application.Parties.Suppliers.Queries.GetSupplierDetail;

[Authorize(Roles = RoleSets.PartiesRead)]
public record GetSupplierDetailQuery(int Id) : IRequest<SupplierDetailDto>;

public class SupplierDetailDto : PartyCardDetailDto
{
    public decimal Balance { get; init; }

    public IReadOnlyList<SupplierLedgerItemDto> Entries { get; init; } = [];
}

public class GetSupplierDetailQueryHandler : IRequestHandler<GetSupplierDetailQuery, SupplierDetailDto>
{
    private readonly IApplicationDbContext _context;

    public GetSupplierDetailQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<SupplierDetailDto> Handle(GetSupplierDetailQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var supplier = await _context.Suppliers
            .AsNoTracking()
            .SingleOrDefaultAsync(card => card.Id == request.Id && card.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.Id, supplier);

        var entries = await _context.SupplierLedgerEntries
            .AsNoTracking()
            .Where(entry => entry.CompanyId == companyId && entry.SupplierId == supplier.Id)
            .OrderByDescending(entry => entry.TransactionDate)
            .ThenByDescending(entry => entry.Id)
            .Select(entry => new SupplierLedgerItemDto
            {
                Id = entry.Id,
                EntryType = entry.EntryType,
                TransactionDate = entry.TransactionDate,
                Amount = entry.Amount,
                PaymentMethod = entry.PaymentMethod,
                DocumentNo = entry.DocumentNo ?? (entry.StockDocument != null ? entry.StockDocument.DocumentNo : null),
                Note = entry.Note
            })
            .ToListAsync(cancellationToken);

        var detail = PartyCardMapper.Fill(new SupplierDetailDto
        {
            Balance = entries.Sum(entry => entry.Amount),
            Entries = entries
        }, supplier);
        detail.CodeLocked = await SupplierCardLock.HasMovementAsync(_context, companyId, supplier.Id, cancellationToken);
        return detail;
    }
}
