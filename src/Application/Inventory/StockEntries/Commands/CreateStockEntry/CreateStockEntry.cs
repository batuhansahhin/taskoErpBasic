using ErpLite.Application.Common;
using ErpLite.Application.Common.Interfaces;
using ErpLite.Application.Common.Security;
using ErpLite.Application.Inventory.StockEntries;
using ErpLite.Domain.Entities;
using ErpLite.Domain.Enums;

namespace ErpLite.Application.Inventory.StockEntries.Commands.CreateStockEntry;

[Authorize]
public record CreateStockEntryCommand : IRequest<int>
{
    public StockDocumentType DocumentType { get; init; }

    public DateOnly DocumentDate { get; init; }

    public int WarehouseId { get; init; }

    public string? Description { get; init; }

    public List<StockEntryLineInput> Lines { get; init; } = [];
}

public class CreateStockEntryCommandHandler : IRequestHandler<CreateStockEntryCommand, int>
{
    private readonly IApplicationDbContext _context;

    public CreateStockEntryCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateStockEntryCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var documentNo = await DocumentNumbers.NextAsync(_context, companyId, request.DocumentType, cancellationToken);

        var document = StockDocument.CreateDraft(
            companyId,
            request.DocumentType,
            documentNo,
            request.DocumentDate,
            request.WarehouseId,
            request.Description);

        foreach (var line in request.Lines)
        {
            document.AddLine(line.StockCardId, line.Quantity, line.UnitCost);
        }

        _context.StockDocuments.Add(document);
        await _context.SaveChangesAsync(cancellationToken);

        return document.Id;
    }
}
