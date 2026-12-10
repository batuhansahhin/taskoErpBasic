using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Finance.ExpenseCards;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Numbering;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;
using Tasko.Domain.Finance;
using Columns = Tasko.Application.Common.Interfaces.FinanceDocumentExcelColumns;

namespace Tasko.Application.Finance.Import;

[Authorize(Roles = RoleSets.Finance)]
public record GetFinanceDocumentTemplateQuery : IRequest<byte[]>;

/// <summary>
/// Finans fişlerini aktarım şablonundan taslak olarak açar; aynı "Fiş Grubu" satırları tek fiş olur.
/// Tek satır hatalıysa hiçbir fiş yazılmaz. Fişler kullanıcı kontrol edip "İşle" diyene kadar taslak kalır.
/// </summary>
[Authorize(Roles = RoleSets.Finance)]
public record ImportFinanceDocumentsCommand(byte[] Content, bool DryRun) : IRequest<FinanceImportDto>;

internal static class FinanceImportLabels
{
    public static readonly IReadOnlyDictionary<FinanceDocumentType, string> Types = new Dictionary<FinanceDocumentType, string>
    {
        [FinanceDocumentType.Collection] = "Tahsilat Makbuzu",
        [FinanceDocumentType.Payment] = "Tediye Makbuzu",
        [FinanceDocumentType.IncomingTransfer] = "Gelen Havale",
        [FinanceDocumentType.OutgoingTransfer] = "Gönderilen Havale",
        [FinanceDocumentType.Virement] = "Virman",
        [FinanceDocumentType.Opening] = "Cari Devir",
        [FinanceDocumentType.Expense] = "Masraf Fişi",
        [FinanceDocumentType.ExpenseRefund] = "Masraf İadesi"
    };

    public static readonly IReadOnlyDictionary<FinanceAccountKind, string> Kinds = new Dictionary<FinanceAccountKind, string>
    {
        [FinanceAccountKind.Customer] = "Müşteri",
        [FinanceAccountKind.Supplier] = "Tedarikçi",
        [FinanceAccountKind.Cash] = "Kasa",
        [FinanceAccountKind.Bank] = "Banka",
        [FinanceAccountKind.Expense] = "Masraf"
    };

    private static readonly Dictionary<string, FinanceDocumentType> TypeKeys = BuildKeys(Types, new Dictionary<string, FinanceDocumentType>
    {
        ["tahsilat"] = FinanceDocumentType.Collection,
        ["tediye"] = FinanceDocumentType.Payment,
        ["ödeme"] = FinanceDocumentType.Payment,
        ["gönderilenhavale"] = FinanceDocumentType.OutgoingTransfer,
        ["gidenhavale"] = FinanceDocumentType.OutgoingTransfer,
        ["masraf"] = FinanceDocumentType.Expense,
        ["devir"] = FinanceDocumentType.Opening
    });

    private static readonly Dictionary<string, FinanceAccountKind> KindKeys = BuildKeys(Kinds, new Dictionary<string, FinanceAccountKind>
    {
        ["cari"] = FinanceAccountKind.Customer
    });

    public static bool TryType(string text, out FinanceDocumentType type) => TypeKeys.TryGetValue(FinanceImportParsing.Key(text), out type);

    public static bool TryKind(string text, out FinanceAccountKind kind) => KindKeys.TryGetValue(FinanceImportParsing.Key(text), out kind);

    private static Dictionary<string, T> BuildKeys<T>(IReadOnlyDictionary<T, string> labels, Dictionary<string, T> aliases)
        where T : struct, Enum
    {
        var keys = new Dictionary<string, T>(aliases, StringComparer.Ordinal);
        foreach (var (value, label) in labels)
        {
            keys[FinanceImportParsing.Key(label)] = value;
            keys[FinanceImportParsing.Key(value.ToString())] = value;
        }

        return keys;
    }
}

public class GetFinanceDocumentTemplateQueryHandler : IRequestHandler<GetFinanceDocumentTemplateQuery, byte[]>
{
    private readonly IFinanceWorkbook _workbook;

    public GetFinanceDocumentTemplateQueryHandler(IFinanceWorkbook workbook) => _workbook = workbook;

    public Task<byte[]> Handle(GetFinanceDocumentTemplateQuery request, CancellationToken cancellationToken)
    {
        var today = DateTime.Today.ToString("dd.MM.yyyy", System.Globalization.CultureInfo.InvariantCulture);
        Dictionary<string, string> Row(string group, string type, string headerKind, string headerCode, string lineKind, string lineCode,
            string amount = "", string debit = "", string credit = "", string vat = "", string note = "", string description = "") => new()
        {
            [Columns.Group] = group, [Columns.Type] = type, [Columns.Date] = today, [Columns.Description] = description,
            [Columns.HeaderKind] = headerKind, [Columns.HeaderCode] = headerCode, [Columns.LineKind] = lineKind, [Columns.LineCode] = lineCode,
            [Columns.Amount] = amount, [Columns.Debit] = debit, [Columns.Credit] = credit, [Columns.VatRate] = vat, [Columns.Note] = note
        };

        return Task.FromResult(_workbook.CreateTemplate("Finans Fişi", Columns.Ordered,
        [
            Row("1", "Tahsilat Makbuzu", "Kasa", "0000000001", "Müşteri", "0000000001", amount: "1500", description: "Peşin tahsilat"),
            Row("1", "Tahsilat Makbuzu", "Kasa", "0000000001", "Müşteri", "0000000002", amount: "250"),
            Row("2", "Gönderilen Havale", "Banka", "102.01-0001", "Tedarikçi", "0000000001", amount: "4000", note: "Kasım ödemesi"),
            Row("3", "Masraf Fişi", "Kasa", "0000000001", "Masraf", "770-0001", amount: "1200", vat: "20", note: "Elektrik faturası"),
            Row("4", "Virman", "", "", "Kasa", "0000000001", credit: "2000"),
            Row("4", "Virman", "", "", "Banka", "102.01-0001", debit: "2000")
        ]));
    }
}

public class ImportFinanceDocumentsCommandHandler : IRequestHandler<ImportFinanceDocumentsCommand, FinanceImportDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IFinanceWorkbook _workbook;

    public ImportFinanceDocumentsCommandHandler(IApplicationDbContext context, IFinanceWorkbook workbook)
    {
        _context = context;
        _workbook = workbook;
    }

    private sealed record Card(int Id, bool IsActive);

    private sealed record DocumentDraft(
        FinanceDocumentType Type, DateOnly Date, string? Description, List<FinanceImportRowDto> Rows, List<FinanceDocumentLineInput> Lines);

    public async Task<FinanceImportDto> Handle(ImportFinanceDocumentsCommand request, CancellationToken cancellationToken)
    {
        var parsed = FinanceImportParsing.ReadRows(_workbook, request.Content, Columns.Ordered);
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var cards = await LoadCardsAsync(companyId, cancellationToken);

        var rows = new List<FinanceImportRowDto>();
        var drafts = new List<DocumentDraft>();
        foreach (var group in parsed.GroupBy(row => row.Get(Columns.Group), StringComparer.OrdinalIgnoreCase))
        {
            var groupRows = group.ToList();
            var first = groupRows[0];
            var rowDtos = groupRows.Select(source => new FinanceImportRowDto { RowNumber = source.RowNumber, Label = group.Key }).ToList();
            rows.AddRange(rowDtos);

            if (group.Key.Length == 0)
            {
                rowDtos.ForEach(row => row.Errors.Add("Fiş Grubu boş olamaz; aynı fişin satırlarına aynı değeri yazın."));
                continue;
            }

            if (!FinanceImportLabels.TryType(first.Get(Columns.Type), out var type))
            {
                rowDtos[0].Errors.Add($"Fiş tipi tanınmadı: \"{first.Get(Columns.Type)}\". {string.Join(", ", FinanceImportLabels.Types.Values)} yazılabilir.");
                continue;
            }

            foreach (var row in rowDtos)
            {
                row.Label = $"{group.Key} · {FinanceImportLabels.Types[type]}";
            }

            var dateOk = FinanceImportParsing.TryDate(first.Get(Columns.Date), out var date);
            if (!dateOk)
            {
                rowDtos[0].Errors.Add("Tarih GG.AA.YYYY biçiminde olmalı.");
            }

            var description = first.Get(Columns.Description);
            if (description.Length > 500)
            {
                rowDtos[0].Errors.Add("Açıklama en fazla 500 karakter olabilir.");
            }

            for (var i = 1; i < groupRows.Count; i++)
            {
                foreach (var column in new[] { Columns.Type, Columns.Date, Columns.HeaderKind, Columns.HeaderCode })
                {
                    var value = groupRows[i].Get(column);
                    if (value.Length > 0 && !string.Equals(FinanceImportParsing.Key(value), FinanceImportParsing.Key(first.Get(column)), StringComparison.Ordinal))
                    {
                        rowDtos[i].Errors.Add($"{column} aynı fişin ilk satırıyla aynı olmalı ({first.Get(column)}).");
                    }
                }
            }

            var rule = FinancePostingRules.For(type);
            var lines = new List<FinanceDocumentLineInput>();
            if (rule.HasHeader)
            {
                var header = ResolveHeader(first, rule, cards, rowDtos[0].Errors);
                if (header is not null)
                {
                    lines.Add(header);
                }
            }

            for (var i = 0; i < groupRows.Count; i++)
            {
                var line = ResolveLine(groupRows[i], type, rule, cards, rowDtos[i].Errors);
                if (line is not null)
                {
                    lines.Add(line);
                }
            }

            if (rowDtos.Any(row => !row.IsValid) || !dateOk)
            {
                continue;
            }

            if (rule.HasHeader)
            {
                lines[0] = lines[0] with { Amount = lines.Skip(1).Sum(line => line.Amount) };
            }

            // Tip kuralı ve denklik, kaydetmeden önce bellekte denetlenir; hata fişin ilk satırına yazılır.
            try
            {
                var probe = FinanceDocument.CreateDraft(companyId, type, "-", date, null);
                foreach (var line in lines)
                {
                    probe.AddLine(line.AccountKind, line.AccountId, line.Side, line.Amount, line.IsHeader, line.Note, line.VatRate);
                }

                probe.Validate();
            }
            catch (DocumentPostingException ex)
            {
                rowDtos[0].Errors.Add(ex.Message);
                continue;
            }

            drafts.Add(new DocumentDraft(type, date, description.Length > 0 ? description : null, rowDtos, lines));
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
                var number = await NumberSeriesBook.NextAsync(_context, companyId, FinancePostingRules.NumberSeriesKey(draft.Type), token);
                var document = FinanceDocument.CreateDraft(companyId, draft.Type, number, draft.Date, draft.Description);
                _context.FinanceDocuments.Add(document);
                await FinanceDocumentBuilder.FillAsync(_context, companyId, document, draft.Lines, token);
                await _context.SaveChangesAsync(token);
                draft.Rows.ForEach(row => row.Label = $"{number} · {FinanceImportLabels.Types[draft.Type]}");
                created.Add(number);
            }
        }, cancellationToken);

        return new FinanceImportDto { Imported = true, ValidCount = rows.Count, ErrorCount = 0, Created = created, Rows = rows };
    }

    private static FinanceDocumentLineInput? ResolveHeader(
        FinanceExcelRow source, FinancePostingRule rule, IReadOnlyDictionary<FinanceAccountKind, Dictionary<string, Card>> cards, List<string> errors)
    {
        var kindText = source.Get(Columns.HeaderKind);
        FinanceAccountKind kind;
        if (kindText.Length == 0 && rule.HeaderKinds.Count == 1)
        {
            kind = rule.HeaderKinds[0];
        }
        else if (!FinanceImportLabels.TryKind(kindText, out kind) || !rule.HeaderKinds.Contains(kind))
        {
            errors.Add($"Başlık kart türü {string.Join(" / ", rule.HeaderKinds.Select(item => FinanceImportLabels.Kinds[item]))} olmalı.");
            return null;
        }

        var id = Find(cards, kind, source.Get(Columns.HeaderCode), "Başlık", errors);
        return id is null ? null : new FinanceDocumentLineInput { AccountKind = kind, AccountId = id.Value, Side = rule.HeaderSide!.Value, IsHeader = true };
    }

    private static FinanceDocumentLineInput? ResolveLine(
        FinanceExcelRow source, FinanceDocumentType type, FinancePostingRule rule,
        IReadOnlyDictionary<FinanceAccountKind, Dictionary<string, Card>> cards, List<string> errors)
    {
        var kindText = source.Get(Columns.LineKind);
        FinanceAccountKind kind;
        if (kindText.Length == 0 && rule.DetailKinds.Count == 1)
        {
            kind = rule.DetailKinds[0];
        }
        else if (!FinanceImportLabels.TryKind(kindText, out kind) || !rule.DetailKinds.Contains(kind))
        {
            errors.Add($"Satır kart türü {string.Join(" / ", rule.DetailKinds.Select(item => FinanceImportLabels.Kinds[item]))} olmalı.");
            return null;
        }

        var id = Find(cards, kind, source.Get(Columns.LineCode), "Satır", errors);

        FinanceSide side;
        decimal amount;
        if (rule.HasHeader)
        {
            side = rule.DetailSide!.Value;
            if (!FinanceImportParsing.TryDecimal(source.Get(Columns.Amount), out amount) || amount <= 0)
            {
                errors.Add($"{FinanceImportLabels.Types[type]} satırında Tutar sıfırdan büyük olmalı.");
                return null;
            }
        }
        else
        {
            var hasDebit = FinanceImportParsing.TryDecimal(source.Get(Columns.Debit), out var debit) && debit > 0;
            var hasCredit = FinanceImportParsing.TryDecimal(source.Get(Columns.Credit), out var credit) && credit > 0;
            if (hasDebit == hasCredit)
            {
                errors.Add($"{FinanceImportLabels.Types[type]} satırında Borç veya Alacak'tan yalnız biri girilmeli.");
                return null;
            }

            side = hasDebit ? FinanceSide.Debit : FinanceSide.Credit;
            amount = hasDebit ? debit : credit;
        }

        if (decimal.Round(amount, 2) != amount)
        {
            errors.Add("Tutar en fazla 2 ondalık olmalı.");
        }

        decimal? vatRate = null;
        var vatText = source.Get(Columns.VatRate);
        if (vatText.Length > 0)
        {
            if (kind != FinanceAccountKind.Expense)
            {
                errors.Add("KDV yalnız masraf satırında girilir.");
            }
            else if (!FinanceImportParsing.TryDecimal(vatText, out var rate) || !ExpenseCardRules.VatRates.Contains(rate))
            {
                errors.Add("KDV oranı 0, 1, 10 veya 20 olmalı.");
            }
            else
            {
                vatRate = rate;
            }
        }

        var note = source.Get(Columns.Note);
        if (note.Length > 250)
        {
            errors.Add("Satır notu en fazla 250 karakter olabilir.");
        }

        return id is null || errors.Count > 0
            ? null
            : new FinanceDocumentLineInput
            {
                AccountKind = kind, AccountId = id.Value, Side = side, Amount = amount, Note = note.Length > 0 ? note : null, VatRate = vatRate
            };
    }

    /// <summary>Kart koduyla eşler. Pasif cari kabul edilir (açık bakiyesi kapatılabilir); kasa, banka ve masraf kartı aktif olmalı.</summary>
    private static int? Find(
        IReadOnlyDictionary<FinanceAccountKind, Dictionary<string, Card>> cards, FinanceAccountKind kind, string code, string place, List<string> errors)
    {
        var label = FinanceImportLabels.Kinds[kind];
        if (code.Length == 0)
        {
            errors.Add($"{place} kart kodu boş ({label}).");
            return null;
        }

        if (!cards[kind].TryGetValue(code, out var card))
        {
            errors.Add($"{label} kartı bulunamadı: {code}.");
            return null;
        }

        if (!card.IsActive && kind is not (FinanceAccountKind.Customer or FinanceAccountKind.Supplier))
        {
            errors.Add($"{label} kartı pasif: {code}.");
            return null;
        }

        return card.Id;
    }

    private async Task<IReadOnlyDictionary<FinanceAccountKind, Dictionary<string, Card>>> LoadCardsAsync(int companyId, CancellationToken cancellationToken)
    {
        static Dictionary<string, Card> Index(IEnumerable<(string Code, int Id, bool IsActive)> items) =>
            items.GroupBy(item => item.Code, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => new Card(group.First().Id, group.First().IsActive), StringComparer.OrdinalIgnoreCase);

        var customers = await _context.Customers.Where(c => c.CompanyId == companyId).Select(c => new { c.Code, c.Id, c.IsActive }).ToListAsync(cancellationToken);
        var suppliers = await _context.Suppliers.Where(c => c.CompanyId == companyId).Select(c => new { c.Code, c.Id, c.IsActive }).ToListAsync(cancellationToken);
        var cash = await _context.CashAccounts.Where(c => c.CompanyId == companyId).Select(c => new { c.Code, c.Id, c.IsActive }).ToListAsync(cancellationToken);
        var banks = await _context.BankAccounts.Where(c => c.CompanyId == companyId).Select(c => new { c.Code, c.Id, c.IsActive }).ToListAsync(cancellationToken);
        var expenses = await _context.ExpenseCards.Where(c => c.CompanyId == companyId).Select(c => new { c.Code, c.Id, c.IsActive }).ToListAsync(cancellationToken);

        return new Dictionary<FinanceAccountKind, Dictionary<string, Card>>
        {
            [FinanceAccountKind.Customer] = Index(customers.Select(c => (c.Code, c.Id, c.IsActive))),
            [FinanceAccountKind.Supplier] = Index(suppliers.Select(c => (c.Code, c.Id, c.IsActive))),
            [FinanceAccountKind.Cash] = Index(cash.Select(c => (c.Code, c.Id, c.IsActive))),
            [FinanceAccountKind.Bank] = Index(banks.Select(c => (c.Code, c.Id, c.IsActive))),
            [FinanceAccountKind.Expense] = Index(expenses.Select(c => (c.Code, c.Id, c.IsActive)))
        };
    }
}
