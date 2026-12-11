using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Setup;

/// <summary>
/// Sprint 10.2: kurulum sihirbazı. Adımlar erp-po kurulum sırasındadır; her adımın durumu kayıtlardan okunur.
/// Önceki zorunlu adım eksikken sonraki adım yapılmışsa uyarı üretilir.
/// </summary>
[Authorize(Roles = RoleSets.Admin)]
public record GetSetupProgressQuery : IRequest<SetupProgressDto>;

public class SetupProgressDto
{
    public IReadOnlyList<SetupStepDto> Steps { get; init; } = [];

    public IReadOnlyList<string> Warnings { get; init; } = [];

    public int CompletedSteps { get; init; }

    public int RequiredSteps { get; init; }

    /// <summary>Tüm zorunlu adımlar tamam.</summary>
    public bool IsComplete { get; init; }
}

public class SetupStepDto
{
    public int Order { get; init; }

    public string Key { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    /// <summary>Panel içi ekran yolu (örn. <c>/stok/kartlar</c>).</summary>
    public string Path { get; init; } = string.Empty;

    public bool IsDone { get; init; }

    /// <summary>İsteğe bağlı adım (örn. tek kişilik işletmede personel); sıra uyarısına girmez.</summary>
    public bool IsOptional { get; init; }

    /// <summary>Adımın kayıt özeti (örn. "12 stok kartı").</summary>
    public string Summary { get; init; } = string.Empty;

    /// <summary>Bu adım yapılmış ama önceki zorunlu bir adım eksik.</summary>
    public bool OutOfOrder { get; init; }
}

public class GetSetupProgressQueryHandler : IRequestHandler<GetSetupProgressQuery, SetupProgressDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IIdentityService _identity;

    public GetSetupProgressQueryHandler(IApplicationDbContext context, IIdentityService identity)
    {
        _context = context;
        _identity = identity;
    }

    public async Task<SetupProgressDto> Handle(GetSetupProgressQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var company = await _context.Companies.AsNoTracking()
            .Where(item => item.Id == companyId)
            .Select(item => new { item.Name, item.TaxNumber, item.TaxOffice, item.ContactAddress })
            .FirstAsync(cancellationToken);
        var users = await _identity.CountUsersAsync();
        var cards = await _context.StockCards.CountAsync(card => card.CompanyId == companyId, cancellationToken);
        var warehouses = await _context.Warehouses.CountAsync(item => item.CompanyId == companyId, cancellationToken);
        var openings = await PostedStockAsync(companyId, StockDocumentType.OpeningEntry, cancellationToken);
        var customers = await _context.Customers.CountAsync(item => item.CompanyId == companyId && !item.IsRetailDefault, cancellationToken);
        var suppliers = await _context.Suppliers.CountAsync(item => item.CompanyId == companyId, cancellationToken);
        var partyOpenings = await _context.FinanceDocuments.CountAsync(
            item => item.CompanyId == companyId && item.DocumentType == FinanceDocumentType.Opening && item.Status == DocumentStatus.Posted, cancellationToken);
        var cash = await _context.CashAccounts.CountAsync(item => item.CompanyId == companyId, cancellationToken);
        var banks = await _context.BankAccounts.CountAsync(item => item.CompanyId == companyId, cancellationToken);
        var receipts = await PostedStockAsync(companyId, StockDocumentType.ManualEntry, cancellationToken);
        var sales = await _context.StockDocuments.CountAsync(
            item => item.CompanyId == companyId && item.Status == DocumentStatus.Posted
                && (item.DocumentType == StockDocumentType.StoreSale || item.DocumentType == StockDocumentType.MarketplaceSale),
            cancellationToken);
        var eArchive = await _context.EArchiveCredentials.CountAsync(item => item.CompanyId == companyId && item.ApiKey != "", cancellationToken);

        var companyDone = !string.IsNullOrWhiteSpace(company.Name) && !string.IsNullOrWhiteSpace(company.TaxNumber)
            && !string.IsNullOrWhiteSpace(company.TaxOffice) && !string.IsNullOrWhiteSpace(company.ContactAddress);

        var drafts = new List<(string Key, string Title, string Description, string Path, bool Done, bool Optional, string Summary)>
        {
            ("firma", "Firma bilgileri", "Unvan, vergi dairesi, vergi no ve adres; e-arşiv faturası bu bilgilerle kesilir.", "/ayarlar/sirket",
                companyDone, false, companyDone ? "Firma bilgileri tamam" : "Vergi dairesi, vergi no veya adres eksik"),
            ("personel", "Personel ve yetkiler", "Kasa, depo ve finans çalışanlarına rol verin. Tek kişilik işletmede atlanabilir.", "/ayarlar/kullanicilar",
                users > 1, true, $"{users} kullanıcı"),
            ("stok-karti", "Stok kartları", "Ürünleri kategori, barkod, alış ve satış fiyatıyla açın veya Excel'den aktarın.", "/stok/kartlar",
                cards > 0, false, $"{cards} stok kartı"),
            ("depo-devir", "Depo ve devir", "Depoları tanımlayın ve açılış stoklarını Devir Girişi ile işleyin.", "/stok/devir-giris",
                warehouses > 0 && openings > 0, false, $"{warehouses} depo, {openings} işlenmiş devir fişi"),
            ("cari", "Müşteri, tedarikçi ve bakiyeler", "Carileri açın; açılış bakiyelerini Cari Devir Fişi ile girin.", "/finans/musteriler",
                customers + suppliers > 0, false, $"{customers} müşteri, {suppliers} tedarikçi, {partyOpenings} işlenmiş devir fişi"),
            ("kasa-banka", "Kasa ve banka", "Nakit kasası ve kart tahsilatının düşeceği banka hesabını açın.", "/finans/kasalar",
                cash > 0 && banks > 0, false, $"{cash} kasa, {banks} banka hesabı"),
            ("ilk-alim", "İlk alım", "Tedarikçiden gelen malı Manuel Giriş ile işleyin.", "/stok/mal-kabul",
                receipts > 0, false, $"{receipts} işlenmiş giriş fişi"),
            ("ilk-satis", "İlk satış", "Mağaza satışını tamamlayın veya kanal siparişini sevk edin.", "/satis/magaza",
                sales > 0, false, $"{sales} işlenmiş satış"),
            ("e-belge", "E-belge", "E-arşiv sağlayıcı anahtarını girin; satışlar E-Faturalar havuzuna düşer.", "/finans/earsiv",
                eArchive > 0, false, eArchive > 0 ? "Sağlayıcı anahtarı kayıtlı" : "Sağlayıcı anahtarı yok")
        };

        var steps = new List<SetupStepDto>();
        var warnings = new List<string>();
        for (var index = 0; index < drafts.Count; index++)
        {
            var draft = drafts[index];
            var missing = drafts.Take(index).Where(earlier => !earlier.Done && !earlier.Optional).Select(earlier => earlier.Title).ToList();
            var outOfOrder = draft.Done && !draft.Optional && missing.Count > 0;
            if (outOfOrder)
            {
                warnings.Add($"\"{draft.Title}\" adımı yapılmış ama önceki adım eksik: {string.Join(", ", missing)}. Sırayla tamamlayın.");
            }

            steps.Add(new SetupStepDto
            {
                Order = index + 1,
                Key = draft.Key,
                Title = draft.Title,
                Description = draft.Description,
                Path = draft.Path,
                IsDone = draft.Done,
                IsOptional = draft.Optional,
                Summary = draft.Summary,
                OutOfOrder = outOfOrder
            });
        }

        var required = steps.Where(step => !step.IsOptional).ToList();
        return new SetupProgressDto
        {
            Steps = steps,
            Warnings = warnings,
            CompletedSteps = required.Count(step => step.IsDone),
            RequiredSteps = required.Count,
            IsComplete = required.All(step => step.IsDone)
        };
    }

    private Task<int> PostedStockAsync(int companyId, StockDocumentType type, CancellationToken cancellationToken) =>
        _context.StockDocuments.CountAsync(
            item => item.CompanyId == companyId && item.DocumentType == type && item.Status == DocumentStatus.Posted, cancellationToken);
}
