using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Finance.ExpenseCards;
using Tasko.Application.Numbering;
using Tasko.Domain.Entities;
using Columns = Tasko.Application.Common.Interfaces.ExpenseCardExcelColumns;

namespace Tasko.Application.Finance.Import;

[Authorize(Roles = RoleSets.Finance)]
public record GetExpenseCardTemplateQuery : IRequest<byte[]>;

/// <summary>Masraf kartlarını aktarım şablonundan toplu açar. Tek satır hatalıysa hiçbir kart yazılmaz.</summary>
[Authorize(Roles = RoleSets.Finance)]
public record ImportExpenseCardsCommand(byte[] Content, bool DryRun) : IRequest<FinanceImportDto>;

public class GetExpenseCardTemplateQueryHandler : IRequestHandler<GetExpenseCardTemplateQuery, byte[]>
{
    private readonly IFinanceWorkbook _workbook;

    public GetExpenseCardTemplateQueryHandler(IFinanceWorkbook workbook) => _workbook = workbook;

    public Task<byte[]> Handle(GetExpenseCardTemplateQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(_workbook.CreateTemplate("Masraf Kartı", Columns.Ordered,
        [
            new Dictionary<string, string>
            {
                [Columns.Name] = "Elektrik Gideri", [Columns.VatRate] = "20", [Columns.Description] = "Mağaza elektrik faturaları", [Columns.Active] = "Evet"
            },
            new Dictionary<string, string>
            {
                [Columns.Name] = "Kargo Gideri", [Columns.VatRate] = "20", [Columns.Active] = "Evet"
            }
        ]));
}

public class ImportExpenseCardsCommandHandler : IRequestHandler<ImportExpenseCardsCommand, FinanceImportDto>
{
    private const decimal DefaultVatRate = 20m;

    private readonly IApplicationDbContext _context;
    private readonly IFinanceWorkbook _workbook;

    public ImportExpenseCardsCommandHandler(IApplicationDbContext context, IFinanceWorkbook workbook)
    {
        _context = context;
        _workbook = workbook;
    }

    public async Task<FinanceImportDto> Handle(ImportExpenseCardsCommand request, CancellationToken cancellationToken)
    {
        var parsed = FinanceImportParsing.ReadRows(_workbook, request.Content, Columns.Ordered);
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var existing = await _context.ExpenseCards.Where(card => card.CompanyId == companyId).Select(card => card.Code).ToListAsync(cancellationToken);
        var taken = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
        var fileCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var rows = new List<FinanceImportRowDto>();
        var drafts = new List<(FinanceImportRowDto Row, string? Code, string Name, decimal VatRate, string? Description, bool IsActive)>();
        foreach (var source in parsed)
        {
            var code = source.Get(Columns.Code);
            var name = source.Get(Columns.Name);
            var row = new FinanceImportRowDto { RowNumber = source.RowNumber, Label = string.IsNullOrEmpty(code) ? name : $"{code} — {name}" };
            rows.Add(row);

            if (code.Length > 0)
            {
                if (code.Length > 32)
                {
                    row.Errors.Add("Kod en fazla 32 karakter olabilir.");
                }
                else if (taken.Contains(code))
                {
                    row.Errors.Add($"{code} kodu kullanılıyor.");
                }
                else if (!fileCodes.Add(code))
                {
                    row.Errors.Add($"{code} kodu dosyada birden fazla kez geçiyor.");
                }
            }

            if (name.Length == 0)
            {
                row.Errors.Add("Masraf kartı adı zorunludur.");
            }
            else if (name.Length > 200)
            {
                row.Errors.Add("Ad en fazla 200 karakter olabilir.");
            }

            var vatText = source.Get(Columns.VatRate);
            var vatRate = DefaultVatRate;
            if (vatText.Length > 0 && (!FinanceImportParsing.TryDecimal(vatText, out vatRate) || !ExpenseCardRules.VatRates.Contains(vatRate)))
            {
                row.Errors.Add("Alış KDV oranı 0, 1, 10 veya 20 olmalı.");
            }

            var description = source.Get(Columns.Description);
            if (description.Length > 500)
            {
                row.Errors.Add("Açıklama en fazla 500 karakter olabilir.");
            }

            var activeText = FinanceImportParsing.Key(source.Get(Columns.Active));
            var isActive = activeText is "" or "evet" or "e" or "1" or "aktif";
            if (!isActive && activeText is not ("hayır" or "h" or "0" or "pasif"))
            {
                row.Errors.Add("Aktif kolonu Evet veya Hayır olmalı.");
            }

            if (row.IsValid)
            {
                drafts.Add((row, code.Length > 0 ? code : null, name, vatRate, description.Length > 0 ? description : null, isActive));
            }
        }

        var errorCount = rows.Count(row => !row.IsValid);
        if (request.DryRun || errorCount > 0)
        {
            return new FinanceImportDto { Imported = false, ValidCount = rows.Count - errorCount, ErrorCount = errorCount, Rows = rows };
        }

        var created = new List<string>();
        await _context.ExecuteInTransactionAsync(async token =>
        {
            foreach (var draft in drafts)
            {
                var card = new ExpenseCard
                {
                    CompanyId = companyId,
                    Code = draft.Code ?? await NextFreeCodeAsync(companyId, taken, fileCodes, token),
                    Name = draft.Name,
                    PurchaseVatRate = draft.VatRate,
                    Description = draft.Description,
                    IsActive = draft.IsActive
                };
                _context.ExpenseCards.Add(card);
                await _context.SaveChangesAsync(token);
                draft.Row.Label = $"{card.Code} — {card.Name}";
                created.Add(card.Code);
            }
        }, cancellationToken);

        return new FinanceImportDto { Imported = true, ValidCount = rows.Count, ErrorCount = 0, Created = created, Rows = rows };
    }

    private async Task<string> NextFreeCodeAsync(int companyId, HashSet<string> taken, HashSet<string> fileCodes, CancellationToken cancellationToken)
    {
        while (true)
        {
            var code = await NumberSeriesBook.NextAsync(_context, companyId, "ExpenseCard", cancellationToken);
            if (!taken.Contains(code) && !fileCodes.Contains(code))
            {
                taken.Add(code);
                return code;
            }
        }
    }
}
