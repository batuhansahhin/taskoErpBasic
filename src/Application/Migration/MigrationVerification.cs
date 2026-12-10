using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Finance.Import;
using Tasko.Domain.Enums;

namespace Tasko.Application.Migration;

/// <summary>Sprint 10.3: göç bakiye kontrol dosyasının kolonları.</summary>
public static class MigrationBalanceColumns
{
    /// <summary>Stok, Müşteri, Tedarikçi, Kasa veya Banka.</summary>
    public const string Kind = "Tür";

    public const string Code = "Kod";

    /// <summary>Yalnız stok satırında; boşsa tüm depoların toplamı.</summary>
    public const string Warehouse = "Depo Kodu";

    /// <summary>Eski sistemdeki bakiye: stokta miktar, carilerde borç (+) / alacak (−), kasa ve bankada bakiye.</summary>
    public const string Expected = "Beklenen Bakiye";

    public static readonly IReadOnlyList<string> Ordered = [Kind, Code, Warehouse, Expected];
}

public class MigrationCheckDto
{
    public string Key { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;

    public bool Passed { get; init; }

    public string Detail { get; init; } = string.Empty;

    /// <summary>Sorunlu kayıtların ilk 20'si.</summary>
    public IReadOnlyList<string> Items { get; init; } = [];
}

public class MigrationChecksDto
{
    public IReadOnlyList<MigrationCheckDto> Checks { get; init; } = [];

    public bool AllPassed { get; init; }
}

public class MigrationBalanceRowDto
{
    public int RowNumber { get; init; }

    public string Kind { get; init; } = string.Empty;

    public string Code { get; init; } = string.Empty;

    public string? Warehouse { get; init; }

    public string? Name { get; init; }

    public decimal? Expected { get; init; }

    public decimal? Actual { get; init; }

    public decimal Difference { get; init; }

    /// <summary>Equal, Different veya Error.</summary>
    public string Status { get; init; } = string.Empty;

    public string? Error { get; init; }
}

public class MigrationBalanceComparisonDto
{
    public IReadOnlyList<MigrationBalanceRowDto> Rows { get; init; } = [];

    public int EqualCount { get; init; }

    public int DifferentCount { get; init; }

    public int ErrorCount { get; init; }

    /// <summary>Tüm satırlar okunmuş ve sıfır farkla eşleşmiş.</summary>
    public bool Matches { get; init; }
}

/// <summary>Kayıtlı veride iç tutarlılık kontrolleri (canlıya geçiş öncesi).</summary>
[Authorize(Roles = RoleSets.Finance)]
public record GetMigrationChecksQuery : IRequest<MigrationChecksDto>;

/// <summary>Eski sistemden alınan bakiyeleri Tasko bakiyeleriyle karşılaştırır; veri değiştirmez.</summary>
[Authorize(Roles = RoleSets.Finance)]
public record CompareMigrationBalancesQuery(byte[] Content) : IRequest<MigrationBalanceComparisonDto>;

[Authorize(Roles = RoleSets.Finance)]
public record GetMigrationBalanceTemplateQuery : IRequest<byte[]>;

public class GetMigrationChecksQueryHandler : IRequestHandler<GetMigrationChecksQuery, MigrationChecksDto>
{
    private const int MaxItems = 20;
    private readonly IApplicationDbContext _context;

    public GetMigrationChecksQueryHandler(IApplicationDbContext context) => _context = context;

    public async Task<MigrationChecksDto> Handle(GetMigrationChecksQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var checks = new List<MigrationCheckDto>
        {
            await StockBalancesAsync(companyId, cancellationToken),
            await NegativeStockAsync(companyId, cancellationToken),
            await PartyLedgersAsync(companyId, cancellationToken),
            await DraftsAsync(companyId, cancellationToken)
        };
        return new MigrationChecksDto { Checks = checks, AllPassed = checks.All(check => check.Passed) };
    }

    /// <summary>Depo bakiyesi tablosu stok hareketlerinin toplamına eşit olmalı.</summary>
    private async Task<MigrationCheckDto> StockBalancesAsync(int companyId, CancellationToken cancellationToken)
    {
        // SQLite sunucu tarafında decimal toplamaz: hareketler bellekte toplanır.
        var movements = (await _context.StockLedgerEntries.AsNoTracking()
                .Where(entry => entry.CompanyId == companyId)
                .Select(entry => new { entry.WarehouseId, entry.StockCardId, entry.Quantity })
                .ToListAsync(cancellationToken))
            .GroupBy(entry => (entry.WarehouseId, entry.StockCardId))
            .ToDictionary(group => group.Key, group => group.Sum(entry => entry.Quantity));
        var balances = await _context.StockBalances.AsNoTracking()
            .Where(balance => balance.CompanyId == companyId)
            .Select(balance => new { balance.WarehouseId, balance.StockCardId, balance.Quantity })
            .ToListAsync(cancellationToken);
        var stored = balances.ToDictionary(balance => (balance.WarehouseId, balance.StockCardId), balance => balance.Quantity);

        var keys = stored.Keys.Union(movements.Keys).ToList();
        var differences = keys
            .Select(key => (Key: key, Stored: stored.GetValueOrDefault(key), Moved: movements.GetValueOrDefault(key)))
            .Where(item => item.Stored != item.Moved)
            .ToList();
        var names = await NamesAsync(companyId, differences.Select(item => item.Key.StockCardId), differences.Select(item => item.Key.WarehouseId), cancellationToken);

        return new MigrationCheckDto
        {
            Key = "stok-bakiye",
            Title = "Stok bakiyesi = stok hareketleri",
            Passed = differences.Count == 0,
            Detail = differences.Count == 0
                ? $"{keys.Count} depo/ürün bakiyesi hareket toplamıyla eşit."
                : $"{differences.Count} depo/ürün bakiyesi hareket toplamından farklı.",
            Items = differences.Take(MaxItems)
                .Select(item => $"{names.Cards.GetValueOrDefault(item.Key.StockCardId)} / {names.Warehouses.GetValueOrDefault(item.Key.WarehouseId)}: bakiye {item.Stored:0.#####}, hareket {item.Moved:0.#####}")
                .ToList()
        };
    }

    private async Task<MigrationCheckDto> NegativeStockAsync(int companyId, CancellationToken cancellationToken)
    {
        var negatives = await _context.StockBalances.AsNoTracking()
            .Where(balance => balance.CompanyId == companyId && balance.Quantity < 0)
            .Select(balance => new { balance.WarehouseId, balance.StockCardId, balance.Quantity })
            .ToListAsync(cancellationToken);
        var names = await NamesAsync(companyId, negatives.Select(item => item.StockCardId), negatives.Select(item => item.WarehouseId), cancellationToken);
        return new MigrationCheckDto
        {
            Key = "eksi-stok",
            Title = "Eksi stok yok",
            Passed = negatives.Count == 0,
            Detail = negatives.Count == 0 ? "Eksi bakiyeli ürün yok." : $"{negatives.Count} depo/ürün eksi bakiyede; devir veya sayımla düzeltin.",
            Items = negatives.Take(MaxItems)
                .Select(item => $"{names.Cards.GetValueOrDefault(item.StockCardId)} / {names.Warehouses.GetValueOrDefault(item.WarehouseId)}: {item.Quantity:0.#####}")
                .ToList()
        };
    }

    /// <summary>İşlenmiş finans fişinin cari satırları cari deftere aynı tutarla yazılmış olmalı.</summary>
    private async Task<MigrationCheckDto> PartyLedgersAsync(int companyId, CancellationToken cancellationToken)
    {
        var lines = await _context.FinanceDocumentLines.AsNoTracking()
            .Where(line => line.FinanceDocument.CompanyId == companyId && line.FinanceDocument.Status == DocumentStatus.Posted
                && (line.CustomerId != null || line.SupplierId != null))
            .Select(line => new { line.FinanceDocumentId, line.FinanceDocument.DocumentNo, line.CustomerId, line.Debit, line.Credit })
            .ToListAsync(cancellationToken);
        // Müşteride borç (+), tedarikçide alacak (+) bakiye artırır (FinancePostingService ile aynı yön).
        var expected = lines.GroupBy(line => (line.FinanceDocumentId, line.DocumentNo))
            .ToDictionary(
                group => group.Key,
                group => (Customer: group.Where(line => line.CustomerId != null).Sum(line => line.Debit - line.Credit),
                          Supplier: group.Where(line => line.CustomerId == null).Sum(line => line.Credit - line.Debit)));
        var ids = expected.Keys.Select(key => key.FinanceDocumentId).ToList();
        var customerLedger = (await _context.CustomerLedgerEntries.AsNoTracking()
                .Where(entry => entry.CompanyId == companyId && entry.FinanceDocumentId != null && ids.Contains(entry.FinanceDocumentId.Value))
                .Select(entry => new { Id = entry.FinanceDocumentId!.Value, entry.Amount })
                .ToListAsync(cancellationToken))
            .GroupBy(entry => entry.Id).ToDictionary(group => group.Key, group => group.Sum(entry => entry.Amount));
        var supplierLedger = (await _context.SupplierLedgerEntries.AsNoTracking()
                .Where(entry => entry.CompanyId == companyId && entry.FinanceDocumentId != null && ids.Contains(entry.FinanceDocumentId.Value))
                .Select(entry => new { Id = entry.FinanceDocumentId!.Value, entry.Amount })
                .ToListAsync(cancellationToken))
            .GroupBy(entry => entry.Id).ToDictionary(group => group.Key, group => group.Sum(entry => entry.Amount));

        var differences = expected
            .Where(item => item.Value.Customer != customerLedger.GetValueOrDefault(item.Key.FinanceDocumentId)
                || item.Value.Supplier != supplierLedger.GetValueOrDefault(item.Key.FinanceDocumentId))
            .Select(item => $"{item.Key.DocumentNo}: fiş müşteri {item.Value.Customer:N2} / defter {customerLedger.GetValueOrDefault(item.Key.FinanceDocumentId):N2}, fiş tedarikçi {item.Value.Supplier:N2} / defter {supplierLedger.GetValueOrDefault(item.Key.FinanceDocumentId):N2}")
            .ToList();
        return new MigrationCheckDto
        {
            Key = "cari-defter",
            Title = "Finans fişi = cari defter",
            Passed = differences.Count == 0,
            Detail = differences.Count == 0
                ? $"Cari satırlı {expected.Count} işlenmiş fiş cari deftere eşit yazılmış."
                : $"{differences.Count} fişin cari satırı cari defterden farklı.",
            Items = differences.Take(MaxItems).ToList()
        };
    }

    /// <summary>Canlıya geçişte taslak bırakılmaz: devir ve açılış fişleri işlenmiş olmalı.</summary>
    private async Task<MigrationCheckDto> DraftsAsync(int companyId, CancellationToken cancellationToken)
    {
        var stock = await _context.StockDocuments.AsNoTracking()
            .Where(document => document.CompanyId == companyId && document.Status == DocumentStatus.Draft)
            .OrderBy(document => document.DocumentNo)
            .Select(document => document.DocumentNo)
            .ToListAsync(cancellationToken);
        var finance = await _context.FinanceDocuments.AsNoTracking()
            .Where(document => document.CompanyId == companyId && document.Status == DocumentStatus.Draft)
            .OrderBy(document => document.DocumentNo)
            .Select(document => document.DocumentNo)
            .ToListAsync(cancellationToken);
        var all = stock.Concat(finance).ToList();
        return new MigrationCheckDto
        {
            Key = "taslak",
            Title = "Bekleyen taslak yok",
            Passed = all.Count == 0,
            Detail = all.Count == 0 ? "Taslak stok veya finans fişi yok." : $"{stock.Count} stok fişi, {finance.Count} finans fişi taslakta; işleyin veya silin.",
            Items = all.Take(MaxItems).ToList()
        };
    }

    private async Task<(Dictionary<int, string> Cards, Dictionary<int, string> Warehouses)> NamesAsync(
        int companyId, IEnumerable<int> cardIds, IEnumerable<int> warehouseIds, CancellationToken cancellationToken)
    {
        var cards = cardIds.Distinct().ToList();
        var warehouses = warehouseIds.Distinct().ToList();
        return (
            await _context.StockCards.AsNoTracking().Where(card => card.CompanyId == companyId && cards.Contains(card.Id))
                .ToDictionaryAsync(card => card.Id, card => $"{card.Code} {card.Name}", cancellationToken),
            await _context.Warehouses.AsNoTracking().Where(item => item.CompanyId == companyId && warehouses.Contains(item.Id))
                .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken));
    }
}

public class CompareMigrationBalancesQueryHandler : IRequestHandler<CompareMigrationBalancesQuery, MigrationBalanceComparisonDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IFinanceWorkbook _workbook;

    public CompareMigrationBalancesQueryHandler(IApplicationDbContext context, IFinanceWorkbook workbook)
    {
        _context = context;
        _workbook = workbook;
    }

    public async Task<MigrationBalanceComparisonDto> Handle(CompareMigrationBalancesQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var rows = FinanceImportParsing.ReadRows(_workbook, request.Content, MigrationBalanceColumns.Ordered);

        var stockCards = await _context.StockCards.AsNoTracking().Where(card => card.CompanyId == companyId)
            .Select(card => new { card.Id, card.Code, card.Name }).ToListAsync(cancellationToken);
        var warehouses = await _context.Warehouses.AsNoTracking().Where(item => item.CompanyId == companyId)
            .Select(item => new { item.Id, item.Code, item.Name }).ToListAsync(cancellationToken);
        var stock = (await _context.StockBalances.AsNoTracking().Where(balance => balance.CompanyId == companyId)
                .Select(balance => new { balance.StockCardId, balance.WarehouseId, balance.Quantity }).ToListAsync(cancellationToken));
        var customers = await _context.Customers.AsNoTracking().Where(item => item.CompanyId == companyId)
            .Select(item => new { item.Id, item.Code, item.Name }).ToListAsync(cancellationToken);
        var customerBalances = (await _context.CustomerLedgerEntries.AsNoTracking().Where(entry => entry.CompanyId == companyId)
                .Select(entry => new { entry.CustomerId, entry.Amount }).ToListAsync(cancellationToken))
            .GroupBy(entry => entry.CustomerId).ToDictionary(group => group.Key, group => group.Sum(entry => entry.Amount));
        var suppliers = await _context.Suppliers.AsNoTracking().Where(item => item.CompanyId == companyId)
            .Select(item => new { item.Id, item.Code, item.Name }).ToListAsync(cancellationToken);
        var supplierBalances = (await _context.SupplierLedgerEntries.AsNoTracking().Where(entry => entry.CompanyId == companyId)
                .Select(entry => new { entry.SupplierId, entry.Amount }).ToListAsync(cancellationToken))
            .GroupBy(entry => entry.SupplierId).ToDictionary(group => group.Key, group => group.Sum(entry => entry.Amount));
        var cashAccounts = await _context.CashAccounts.AsNoTracking().Where(item => item.CompanyId == companyId)
            .Select(item => new { item.Id, item.Code, item.Name }).ToListAsync(cancellationToken);
        var bankAccounts = await _context.BankAccounts.AsNoTracking().Where(item => item.CompanyId == companyId)
            .Select(item => new { item.Id, item.Code, item.Name }).ToListAsync(cancellationToken);
        var cashBalances = await FinanceAccountBalances.CashAsync(_context, companyId, cancellationToken);
        var bankBalances = await FinanceAccountBalances.BankAsync(_context, companyId, cancellationToken);

        var result = new List<MigrationBalanceRowDto>();
        foreach (var row in rows)
        {
            var kind = row.Get(MigrationBalanceColumns.Kind);
            var code = row.Get(MigrationBalanceColumns.Code);
            var warehouseCode = row.Get(MigrationBalanceColumns.Warehouse);
            var expectedText = row.Get(MigrationBalanceColumns.Expected);

            MigrationBalanceRowDto Fail(string error, string? name = null) => new()
            {
                RowNumber = row.RowNumber,
                Kind = kind,
                Code = code,
                Warehouse = string.IsNullOrEmpty(warehouseCode) ? null : warehouseCode,
                Name = name,
                Status = "Error",
                Error = error
            };

            if (!FinanceImportParsing.TryDecimal(expectedText, out var expected))
            {
                result.Add(Fail("Beklenen bakiye sayı olmalı."));
                continue;
            }

            string? name;
            decimal actual;
            switch (FinanceImportParsing.Key(kind))
            {
                case "stok":
                {
                    var card = stockCards.FirstOrDefault(item => string.Equals(item.Code, code, StringComparison.OrdinalIgnoreCase));
                    if (card is null)
                    {
                        result.Add(Fail("Stok kartı bulunamadı."));
                        continue;
                    }

                    name = card.Name;
                    var lines = stock.Where(balance => balance.StockCardId == card.Id);
                    if (warehouseCode.Length > 0)
                    {
                        var warehouse = warehouses.FirstOrDefault(item => string.Equals(item.Code, warehouseCode, StringComparison.OrdinalIgnoreCase));
                        if (warehouse is null)
                        {
                            result.Add(Fail("Depo bulunamadı.", name));
                            continue;
                        }

                        lines = lines.Where(balance => balance.WarehouseId == warehouse.Id);
                    }

                    actual = lines.Sum(balance => balance.Quantity);
                    break;
                }
                case "müşteri":
                {
                    var customer = customers.FirstOrDefault(item => string.Equals(item.Code, code, StringComparison.OrdinalIgnoreCase));
                    if (customer is null)
                    {
                        result.Add(Fail("Müşteri bulunamadı."));
                        continue;
                    }

                    (name, actual) = (customer.Name, customerBalances.GetValueOrDefault(customer.Id));
                    break;
                }
                case "tedarikçi":
                {
                    var supplier = suppliers.FirstOrDefault(item => string.Equals(item.Code, code, StringComparison.OrdinalIgnoreCase));
                    if (supplier is null)
                    {
                        result.Add(Fail("Tedarikçi bulunamadı."));
                        continue;
                    }

                    (name, actual) = (supplier.Name, supplierBalances.GetValueOrDefault(supplier.Id));
                    break;
                }
                case "kasa":
                {
                    var cash = cashAccounts.FirstOrDefault(item => string.Equals(item.Code, code, StringComparison.OrdinalIgnoreCase));
                    if (cash is null)
                    {
                        result.Add(Fail("Kasa bulunamadı."));
                        continue;
                    }

                    (name, actual) = (cash.Name, cashBalances.GetValueOrDefault(cash.Id));
                    break;
                }
                case "banka":
                {
                    var bank = bankAccounts.FirstOrDefault(item => string.Equals(item.Code, code, StringComparison.OrdinalIgnoreCase));
                    if (bank is null)
                    {
                        result.Add(Fail("Banka hesabı bulunamadı."));
                        continue;
                    }

                    (name, actual) = (bank.Name, bankBalances.GetValueOrDefault(bank.Id));
                    break;
                }
                default:
                    result.Add(Fail("Tür Stok, Müşteri, Tedarikçi, Kasa veya Banka olmalı."));
                    continue;
            }

            var difference = actual - expected;
            result.Add(new MigrationBalanceRowDto
            {
                RowNumber = row.RowNumber,
                Kind = kind,
                Code = code,
                Warehouse = string.IsNullOrEmpty(warehouseCode) ? null : warehouseCode,
                Name = name,
                Expected = expected,
                Actual = actual,
                Difference = difference,
                Status = difference == 0 ? "Equal" : "Different"
            });
        }

        var equal = result.Count(row => row.Status == "Equal");
        var different = result.Count(row => row.Status == "Different");
        var errors = result.Count(row => row.Status == "Error");
        return new MigrationBalanceComparisonDto
        {
            Rows = result,
            EqualCount = equal,
            DifferentCount = different,
            ErrorCount = errors,
            Matches = result.Count > 0 && different == 0 && errors == 0
        };
    }
}

public class GetMigrationBalanceTemplateQueryHandler : IRequestHandler<GetMigrationBalanceTemplateQuery, byte[]>
{
    private readonly IFinanceWorkbook _workbook;

    public GetMigrationBalanceTemplateQueryHandler(IFinanceWorkbook workbook) => _workbook = workbook;

    public Task<byte[]> Handle(GetMigrationBalanceTemplateQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<IReadOnlyDictionary<string, string>> samples =
        [
            Sample("Stok", "KUP-0001", "", "25"),
            Sample("Stok", "KUP-0001", "MRK", "20"),
            Sample("Müşteri", "0000000001", "", "1.250,50"),
            Sample("Tedarikçi", "0000000001", "", "4.000"),
            Sample("Kasa", "100.01-0001", "", "3.500"),
            Sample("Banka", "102.01-0001", "", "12.000")
        ];
        return Task.FromResult(_workbook.CreateTemplate("Bakiye Kontrol", MigrationBalanceColumns.Ordered, samples));
    }

    private static IReadOnlyDictionary<string, string> Sample(string kind, string code, string warehouse, string expected) =>
        new Dictionary<string, string>
        {
            [MigrationBalanceColumns.Kind] = kind,
            [MigrationBalanceColumns.Code] = code,
            [MigrationBalanceColumns.Warehouse] = warehouse,
            [MigrationBalanceColumns.Expected] = expected
        };
}
