using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Inventory.StockEntries;
using Tasko.Application.Inventory.StockAdjustments;
using Tasko.Application.Inventory.StockEntries.Commands.CreateStockEntry;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Inventory.StockEntries.Commands.ImportOpeningStock;

[Authorize(Roles = RoleSets.StockMovements)]
public record ImportOpeningStockCommand(int WarehouseId, DateOnly DocumentDate, byte[] Content, bool DryRun) : IRequest<OpeningStockImportDto>;

public class OpeningStockImportRowDto
{
    public int RowNumber { get; init; }

    public string Barcode { get; init; } = string.Empty;

    public bool IsValid { get; init; }

    public string? Error { get; init; }
}

public class OpeningStockImportDto
{
    public int? DocumentId { get; init; }

    public string? DocumentNo { get; init; }

    public IReadOnlyList<OpeningStockImportRowDto> Rows { get; init; } = [];
}

public class ImportOpeningStockCommandHandler : IRequestHandler<ImportOpeningStockCommand, OpeningStockImportDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IOpeningStockWorkbook _workbook;
    private readonly ISender _sender;

    public ImportOpeningStockCommandHandler(IApplicationDbContext context, IOpeningStockWorkbook workbook, ISender sender)
    {
        _context = context;
        _workbook = workbook;
        _sender = sender;
    }

    public async Task<OpeningStockImportDto> Handle(ImportOpeningStockCommand request, CancellationToken cancellationToken)
    {
        if (request.WarehouseId <= 0)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.WarehouseId), "Depo seçin.")]);
        }

        if (request.DocumentDate == default)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.DocumentDate), "Belge tarihi zorunludur.")]);
        }

        IReadOnlyList<OpeningStockExcelRow> parsed;
        try
        {
            parsed = _workbook.Read(request.Content);
        }
        catch (Exception ex) when (ex is not ValidationException)
        {
            throw new ValidationException([new ValidationFailure("file", "Excel dosyası okunamadı.")]);
        }

        if (parsed.Count == 0)
        {
            throw new ValidationException([new ValidationFailure("file", "Excel dosyasında satır yok.")]);
        }

        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        await StockAdjustment.RequireWarehouseAsync(_context, companyId, request.WarehouseId, cancellationToken);
        var rows = new List<OpeningStockImportRowDto>();
        var lines = new List<StockEntryLineInput>();
        foreach (var row in parsed)
        {
            string? error = null;
            if (row.Quantity <= 0)
            {
                error = "Miktar sıfırdan büyük olmalı.";
            }
            else if (row.UnitCost < 0)
            {
                error = "Birim maliyet negatif olamaz.";
            }
            else
            {
                try
                {
                    var card = await StockAdjustment.ResolveCardAsync(_context, companyId, null, row.Barcode, cancellationToken);
                    lines.Add(new StockEntryLineInput { StockCardId = card.Id, Quantity = row.Quantity, UnitCost = row.UnitCost });
                }
                catch (ValidationException)
                {
                    error = $"Barkod bulunamadı: {row.Barcode}";
                }
            }

            rows.Add(new OpeningStockImportRowDto
            {
                RowNumber = row.RowNumber,
                Barcode = row.Barcode,
                IsValid = error is null,
                Error = error
            });
        }

        int? documentId = null;
        string? documentNo = null;
        if (!request.DryRun && lines.Count > 0)
        {
            documentId = await _sender.Send(new CreateStockEntryCommand
            {
                DocumentType = StockDocumentType.OpeningEntry,
                DocumentDate = request.DocumentDate,
                WarehouseId = request.WarehouseId,
                Description = "Devir giriş",
                Lines = lines
            }, cancellationToken);
            documentNo = await _context.StockDocuments
                .Where(item => item.Id == documentId)
                .Select(item => item.DocumentNo)
                .SingleAsync(cancellationToken);
        }

        return new OpeningStockImportDto { DocumentId = documentId, DocumentNo = documentNo, Rows = rows };
    }
}
