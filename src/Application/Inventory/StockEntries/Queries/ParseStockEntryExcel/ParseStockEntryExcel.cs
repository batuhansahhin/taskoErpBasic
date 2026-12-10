using FluentValidation.Results;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Inventory;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Inventory.StockEntries.Queries.ParseStockEntryExcel;

/// <summary>Taslak Excel'i çözer; fiş oluşturmaz. Geçerli satırlar forma aktarılır, hatalar satır numarasıyla döner.
/// Sayım (<see cref="StockEntryExcelKind.Count"/>) modunda miktar sayılan miktardır ve 0 geçerlidir.</summary>
[Authorize(Roles = RoleSets.StockMovements)]
public record ParseStockEntryExcelQuery(byte[] Content, StockEntryExcelKind Kind = StockEntryExcelKind.Entry) : IRequest<StockEntryExcelImportDto>;

public class StockEntryExcelLineDto
{
    public int RowNumber { get; init; }

    public int StockCardId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string Barcode { get; init; } = string.Empty;

    public decimal Quantity { get; init; }

    /// <summary>Null: Excel'de boş; maliyet kaydederken backend kuralıyla dolar.</summary>
    public decimal? UnitCost { get; init; }

    public string? Note { get; init; }
}

public class StockEntryExcelErrorDto
{
    public int RowNumber { get; init; }

    public string Message { get; init; } = string.Empty;
}

public class StockEntryExcelImportDto
{
    public IReadOnlyList<StockEntryExcelLineDto> Lines { get; init; } = [];

    public IReadOnlyList<StockEntryExcelErrorDto> Errors { get; init; } = [];
}

public class ParseStockEntryExcelQueryHandler : IRequestHandler<ParseStockEntryExcelQuery, StockEntryExcelImportDto>
{
    public const int MaxRows = 1000;
    private const int NoteMaxLength = 250;

    private readonly IApplicationDbContext _context;
    private readonly IStockEntryWorkbook _workbook;

    public ParseStockEntryExcelQueryHandler(IApplicationDbContext context, IStockEntryWorkbook workbook)
    {
        _context = context;
        _workbook = workbook;
    }

    public async Task<StockEntryExcelImportDto> Handle(ParseStockEntryExcelQuery request, CancellationToken cancellationToken)
    {
        StockEntryExcelSheet sheet;
        try
        {
            sheet = _workbook.Read(request.Content, request.Kind);
        }
        catch (Exception ex) when (ex is not ValidationException)
        {
            throw Invalid("Excel dosyası okunamadı. Taslak Excel şablonunu kullanın.");
        }

        if (sheet.MissingColumns.Count > 0)
        {
            throw Invalid($"Şablon kolonu eksik: {string.Join(", ", sheet.MissingColumns)}. Taslak Excel şablonunu kullanın.");
        }

        if (sheet.Rows.Count == 0)
        {
            throw Invalid("Excel dosyasında satır yok. Satırlar 3. satırdan başlar (2. satır örnektir).");
        }

        if (sheet.Rows.Count > MaxRows)
        {
            throw Invalid($"Tek seferde en fazla {MaxRows} satır içeri alınabilir.");
        }

        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var cards = await CardsByKeyAsync(companyId, sheet.Rows, cancellationToken);
        var lines = new List<StockEntryExcelLineDto>();
        var errors = new List<StockEntryExcelErrorDto>();
        foreach (var row in sheet.Rows)
        {
            var problem = request.Kind == StockEntryExcelKind.Count
                ? ValidateCount(row, cards, out var card)
                : Validate(row, cards, out card);
            if (problem is not null)
            {
                errors.Add(new StockEntryExcelErrorDto { RowNumber = row.RowNumber, Message = $"Satır {row.RowNumber}: {problem}" });
                continue;
            }

            lines.Add(new StockEntryExcelLineDto
            {
                RowNumber = row.RowNumber,
                StockCardId = card!.Id,
                Code = card.Code,
                Name = card.Name,
                Barcode = card.Barcode,
                Quantity = row.Quantity!.Value,
                UnitCost = request.Kind == StockEntryExcelKind.Count ? null : row.UnitCost,
                Note = request.Kind == StockEntryExcelKind.Count || row.Note.Length == 0 ? null : row.Note
            });
        }

        return new StockEntryExcelImportDto { Lines = lines, Errors = errors };
    }

    private static string? ValidateCard(StockEntryExcelRow row, IReadOnlyDictionary<string, CardMatch> cards, out CardMatch? card)
    {
        card = null;
        if (row.Code.Length == 0)
        {
            return "Stok kodu / barkod boş.";
        }

        if (!cards.TryGetValue(row.Code.ToLowerInvariant(), out card))
        {
            return $"'{row.Code}' kodlu ürün bulunamadı.";
        }

        return card.TracksStock ? null : $"'{row.Code}' {StockCardKinds.ServiceNotAllowedMessage}";
    }

    private static string? ValidateCount(StockEntryExcelRow row, IReadOnlyDictionary<string, CardMatch> cards, out CardMatch? card)
    {
        var problem = ValidateCard(row, cards, out card);
        if (problem is not null)
        {
            return problem;
        }

        if (row.QuantityText.Length == 0)
        {
            return "Sayılan miktar boş. Ürün yoksa 0 yazın.";
        }

        if (row.Quantity is null)
        {
            return $"Sayılan miktar sayı değil ('{row.QuantityText}').";
        }

        return row.Quantity < 0 ? "Sayılan miktar negatif olamaz." : null;
    }

    private static string? Validate(StockEntryExcelRow row, IReadOnlyDictionary<string, CardMatch> cards, out CardMatch? card)
    {
        var problem = ValidateCard(row, cards, out card);
        if (problem is not null)
        {
            return problem;
        }

        if (row.QuantityText.Length == 0)
        {
            return "Miktar boş.";
        }

        if (row.Quantity is null)
        {
            return $"Miktar sayı değil ('{row.QuantityText}').";
        }

        if (row.Quantity <= 0)
        {
            return "Miktar 0'dan büyük olmalı.";
        }

        if (row.UnitCostText.Length > 0 && row.UnitCost is null)
        {
            return $"Birim maliyet geçerli bir sayı değil ('{row.UnitCostText}').";
        }

        if (row.UnitCost < 0)
        {
            return "Birim maliyet negatif olamaz.";
        }

        return row.Note.Length > NoteMaxLength ? $"Satır notu en fazla {NoteMaxLength} karakter olabilir." : null;
    }

    /// <summary>Anahtar: küçük harfli stok kodu, ana barkod veya ek barkod. Öncelik kod → ana barkod → ek barkod.</summary>
    private async Task<IReadOnlyDictionary<string, CardMatch>> CardsByKeyAsync(
        int companyId,
        IReadOnlyList<StockEntryExcelRow> rows,
        CancellationToken cancellationToken)
    {
        var keys = rows.Select(row => row.Code.ToLowerInvariant()).Where(key => key.Length > 0).Distinct().ToList();
        var cards = await _context.StockCards.AsNoTracking()
            .Where(card => card.CompanyId == companyId && card.IsActive
                && (keys.Contains(card.Code.ToLower()) || (card.Barcode != null && keys.Contains(card.Barcode.ToLower()))))
            .Select(card => new { card.Id, card.Code, card.Name, card.Barcode, card.CardType })
            .ToListAsync(cancellationToken);
        var extras = await _context.StockCardBarcodes.AsNoTracking()
            .Where(item => item.CompanyId == companyId && keys.Contains(item.Barcode.ToLower())
                && item.StockCard.IsActive)
            .Select(item => new
            {
                item.Barcode,
                Card = new { item.StockCard.Id, item.StockCard.Code, item.StockCard.Name, item.StockCard.Barcode, item.StockCard.CardType }
            })
            .ToListAsync(cancellationToken);

        static CardMatch Match(int id, string code, string name, string? barcode, Domain.Enums.StockCardType type) =>
            new(id, code, name, barcode ?? string.Empty, StockCardKinds.TracksStock(type));

        var result = new Dictionary<string, CardMatch>();
        foreach (var extra in extras.OrderBy(item => item.Card.Code))
        {
            result[extra.Barcode.ToLowerInvariant()] = Match(extra.Card.Id, extra.Card.Code, extra.Card.Name, extra.Card.Barcode, extra.Card.CardType);
        }

        foreach (var card in cards.Where(item => item.Barcode != null).OrderByDescending(item => item.Code))
        {
            result[card.Barcode!.ToLowerInvariant()] = Match(card.Id, card.Code, card.Name, card.Barcode, card.CardType);
        }

        foreach (var card in cards)
        {
            result[card.Code.ToLowerInvariant()] = Match(card.Id, card.Code, card.Name, card.Barcode, card.CardType);
        }

        return result;
    }

    private static ValidationException Invalid(string message) => new([new ValidationFailure("file", message)]);

    public record CardMatch(int Id, string Code, string Name, string Barcode, bool TracksStock);
}
