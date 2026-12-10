using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Inventory.StockEntries.Queries.GetStockEntry;

[Authorize(Roles = RoleSets.StockMovements)]
public record GetStockEntryQuery(int Id) : IRequest<StockEntryDetailDto>;

public class StockEntryLineDto
{
    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string Barcode { get; init; } = string.Empty;

    public decimal Quantity { get; init; }

    public decimal UnitCost { get; init; }

    public string? Note { get; init; }

    /// <summary>Satırın stok yönü: 1 giriş, -1 çıkış. Null ise belgenin <see cref="StockEntryDetailDto.MovementSign"/> değeri geçerlidir (sayımda satır bazında dolu).</summary>
    public int? MovementSign { get; init; }
}

public class StockEntryDetailDto
{
    public int Id { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    public DateOnly DocumentDate { get; init; }

    public string WarehouseName { get; init; } = string.Empty;

    public string? Description { get; init; }

    public string? PartyAddress { get; init; }

    public DocumentStatus Status { get; init; }

    /// <summary>Belge stok yönü (1 giriş, -1 çıkış); satırda yön yoksa bu kullanılır.</summary>
    public int? MovementSign { get; init; }

    public IReadOnlyList<StockEntryLineDto> Lines { get; init; } = [];
}

public class GetStockEntryQueryHandler : IRequestHandler<GetStockEntryQuery, StockEntryDetailDto>
{
    private readonly IApplicationDbContext _context;

    public GetStockEntryQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<StockEntryDetailDto> Handle(GetStockEntryQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var document = await _context.StockDocuments
            .AsNoTracking()
            .Where(item => item.CompanyId == companyId && item.Id == request.Id)
            .Select(item => new StockEntryDetailDto
            {
                Id = item.Id,
                DocumentNo = item.DocumentNo,
                DocumentDate = item.DocumentDate,
                WarehouseName = item.Warehouse.Name,
                Description = item.Description,
                PartyAddress = item.PartyAddressText,
                Status = item.Status,
                MovementSign = item.MovementSign,
                Lines = item.Lines
                    .OrderBy(line => line.Id)
                    .Select(line => new StockEntryLineDto
                    {
                        Code = line.StockCard.Code,
                        Name = line.StockCard.Name,
                        Barcode = line.StockCard.Barcode ?? string.Empty,
                        Quantity = line.Quantity,
                        UnitCost = line.UnitCost,
                        Note = line.Note,
                        MovementSign = line.MovementSign
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        Guard.Against.NotFound(request.Id, document);
        return document!;
    }
}
