using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Numbering;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Finance;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Finance.Banks;

public class CardCategoryDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;
}

public class BankDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string? SwiftCode { get; init; }

    public int CardCategoryId { get; init; }

    public string CategoryCode { get; init; } = string.Empty;

    public string CategoryName { get; init; } = string.Empty;

    public bool IsActive { get; init; }

    public int AccountCount { get; init; }

    /// <summary>Hesabı olan banka kartı silinemez.</summary>
    public bool IsLocked { get; init; }
}

public class BankFormDto
{
    public string NextCode { get; init; } = string.Empty;

    public int DefaultCategoryId { get; init; }

    public IReadOnlyList<CardCategoryDto> Categories { get; init; } = [];
}

/// <summary>Banka kartı kategorileri: şirkette hiç yoksa varsayılan liste (102, 102.01, 102.02) açılır.</summary>
internal static class BankCategoryBook
{
    public const string DefaultCode = "102.01";

    public static async Task<List<CardCategory>> EnsureAsync(IApplicationDbContext context, int companyId, CancellationToken cancellationToken)
    {
        var existing = await context.CardCategories
            .Where(item => item.CompanyId == companyId && item.Kind == CardCategoryKind.Bank)
            .OrderBy(item => item.Code)
            .ToListAsync(cancellationToken);
        if (existing.Count > 0)
        {
            return existing;
        }

        (string Code, string Name)[] defaults = [("102", "Bankalar"), ("102.01", "Vadesiz"), ("102.02", "Vadeli")];
        foreach (var (code, name) in defaults)
        {
            context.CardCategories.Add(new CardCategory { CompanyId = companyId, Kind = CardCategoryKind.Bank, Code = code, Name = name });
        }

        await context.SaveChangesAsync(cancellationToken);
        return await context.CardCategories
            .Where(item => item.CompanyId == companyId && item.Kind == CardCategoryKind.Bank)
            .OrderBy(item => item.Code)
            .ToListAsync(cancellationToken);
    }
}

[Authorize(Roles = RoleSets.Finance)]
public record GetBanksQuery : IRequest<IReadOnlyList<BankDto>>;

public class GetBanksQueryHandler : IRequestHandler<GetBanksQuery, IReadOnlyList<BankDto>>
{
    private readonly IApplicationDbContext _context;

    public GetBanksQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<BankDto>> Handle(GetBanksQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var counts = await _context.BankAccounts.AsNoTracking()
            .Where(item => item.CompanyId == companyId)
            .GroupBy(item => item.BankId)
            .Select(group => new { BankId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.BankId, item => item.Count, cancellationToken);
        var banks = await _context.Banks.AsNoTracking()
            .Include(item => item.CardCategory)
            .Where(item => item.CompanyId == companyId)
            .OrderBy(item => item.Code)
            .ToListAsync(cancellationToken);
        return banks.Select(item => BankMapper.ToDto(item, counts.GetValueOrDefault(item.Id))).ToList();
    }
}

internal static class BankMapper
{
    public static BankDto ToDto(Bank bank, int accountCount) => new()
    {
        Id = bank.Id,
        Code = bank.Code,
        Name = bank.Name,
        SwiftCode = bank.SwiftCode,
        CardCategoryId = bank.CardCategoryId,
        CategoryCode = bank.CardCategory.Code,
        CategoryName = bank.CardCategory.Name,
        IsActive = bank.IsActive,
        AccountCount = accountCount,
        IsLocked = accountCount > 0
    };
}

[Authorize(Roles = RoleSets.Finance)]
public record GetBankFormQuery : IRequest<BankFormDto>;

public class GetBankFormQueryHandler : IRequestHandler<GetBankFormQuery, BankFormDto>
{
    private readonly IApplicationDbContext _context;

    public GetBankFormQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<BankFormDto> Handle(GetBankFormQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var categories = await BankCategoryBook.EnsureAsync(_context, companyId, cancellationToken);
        var fallback = categories.FirstOrDefault(item => item.Code == BankCategoryBook.DefaultCode) ?? categories[0];
        return new BankFormDto
        {
            NextCode = await NumberSeriesBook.PeekAsync(_context, companyId, "Bank", cancellationToken),
            DefaultCategoryId = fallback.Id,
            Categories = categories.Select(item => new CardCategoryDto { Id = item.Id, Code = item.Code, Name = item.Name }).ToList()
        };
    }
}

[Authorize(Roles = RoleSets.Finance)]
public record SaveBankCommand : IRequest<BankDto>
{
    public int? Id { get; init; }

    /// <summary>Yeni kartta boş bırakılır; kod banka kartı serisinden gelir. Değiştirmede zorunludur.</summary>
    public string? Code { get; init; }

    public string Name { get; init; } = string.Empty;

    /// <summary>İsteğe bağlı; girilirse 8 veya 11 karakterlik geçerli BIC.</summary>
    public string? SwiftCode { get; init; }

    public int? CardCategoryId { get; init; }

    public bool IsActive { get; init; } = true;
}

public class SaveBankCommandValidator : AbstractValidator<SaveBankCommand>
{
    public SaveBankCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().WithMessage("Banka adı zorunludur.").MaximumLength(120);
        RuleFor(command => command.SwiftCode)
            .Must(SwiftRules.IsValid).WithMessage("SWIFT kodu geçersiz: 8 veya 11 karakter olmalı (örn. TGBATRIS).")
            .When(command => !string.IsNullOrWhiteSpace(command.SwiftCode));
        RuleFor(command => command.CardCategoryId).NotNull().WithMessage("Kategori seçilmelidir.");
        RuleFor(command => command.Code).MaximumLength(32);
        RuleFor(command => command.Code).NotEmpty().When(command => command.Id is not null).WithMessage("Banka kodu zorunludur.");
    }
}

public class SaveBankCommandHandler : IRequestHandler<SaveBankCommand, BankDto>
{
    private readonly IApplicationDbContext _context;

    public SaveBankCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<BankDto> Handle(SaveBankCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var categories = await BankCategoryBook.EnsureAsync(_context, companyId, cancellationToken);
        var category = categories.SingleOrDefault(item => item.Id == request.CardCategoryId)
            ?? throw new ValidationException([new ValidationFailure(nameof(request.CardCategoryId), "Seçilen kategori bulunamadı.")]);
        var swift = string.IsNullOrWhiteSpace(request.SwiftCode) ? null : SwiftRules.Normalize(request.SwiftCode);
        var name = request.Name.Trim();

        Bank bank;
        if (request.Id is int id)
        {
            var existing = await _context.Banks.SingleOrDefaultAsync(item => item.Id == id && item.CompanyId == companyId, cancellationToken);
            Guard.Against.NotFound(id, existing);
            bank = existing;
            var code = request.Code!.Trim();
            await EnsureUniqueAsync(companyId, code, name, swift, bank.Id, cancellationToken);
            bank.Code = code;
        }
        else
        {
            bank = new Bank
            {
                CompanyId = companyId,
                Code = await NumberSeriesBook.NextAsync(_context, companyId, "Bank", cancellationToken)
            };
            await EnsureUniqueAsync(companyId, bank.Code, name, swift, 0, cancellationToken);
            _context.Banks.Add(bank);
        }

        bank.Name = name;
        bank.SwiftCode = swift;
        bank.CardCategory = category;
        bank.CardCategoryId = category.Id;
        bank.IsActive = request.IsActive;

        await _context.SaveChangesAsync(cancellationToken);
        var accountCount = await _context.BankAccounts.CountAsync(item => item.BankId == bank.Id, cancellationToken);
        return BankMapper.ToDto(bank, accountCount);
    }

    private async Task EnsureUniqueAsync(int companyId, string code, string name, string? swift, int exceptId, CancellationToken cancellationToken)
    {
        var others = _context.Banks.Where(item => item.CompanyId == companyId && item.Id != exceptId);
        if (await others.AnyAsync(item => item.Code == code, cancellationToken))
        {
            throw new ValidationException([new ValidationFailure(nameof(SaveBankCommand.Code), "Banka kodu zaten var.")]);
        }

        if (await others.AnyAsync(item => item.Name == name, cancellationToken))
        {
            throw new ValidationException([new ValidationFailure(nameof(SaveBankCommand.Name), "Bu isimde bir banka kartı zaten var.")]);
        }

        if (swift is not null && await others.AnyAsync(item => item.SwiftCode == swift, cancellationToken))
        {
            throw new ValidationException([new ValidationFailure(nameof(SaveBankCommand.SwiftCode), "Bu SWIFT kodu başka bir banka kartında kayıtlı.")]);
        }
    }
}

[Authorize(Roles = RoleSets.Finance)]
public record DeleteBankCommand(int Id) : IRequest;

public class DeleteBankCommandHandler : IRequestHandler<DeleteBankCommand>
{
    private readonly IApplicationDbContext _context;

    public DeleteBankCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(DeleteBankCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var bank = await _context.Banks.SingleOrDefaultAsync(item => item.Id == request.Id && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.Id, bank);

        if (await _context.BankAccounts.AnyAsync(item => item.BankId == bank.Id, cancellationToken))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Id), "Hesabı olan banka kartı silinemez. Kartı pasife alın.")]);
        }

        _context.Banks.Remove(bank);
        await _context.SaveChangesAsync(cancellationToken);
    }
}

public class ImportBanksResultDto
{
    public int Imported { get; init; }

    /// <summary>Adı veya SWIFT'i zaten kayıtlı olduğu için atlananlar.</summary>
    public int Skipped { get; init; }
}

/// <summary>Başlangıç banka listesini (<see cref="DefaultBankCatalog"/>) varsayılan kategoriyle ekler; kayıtlı olanlara dokunmaz.</summary>
[Authorize(Roles = RoleSets.Finance)]
public record ImportDefaultBanksCommand : IRequest<ImportBanksResultDto>;

public class ImportDefaultBanksCommandHandler : IRequestHandler<ImportDefaultBanksCommand, ImportBanksResultDto>
{
    private readonly IApplicationDbContext _context;

    public ImportDefaultBanksCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<ImportBanksResultDto> Handle(ImportDefaultBanksCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var categories = await BankCategoryBook.EnsureAsync(_context, companyId, cancellationToken);
        var category = categories.FirstOrDefault(item => item.Code == BankCategoryBook.DefaultCode) ?? categories[0];

        var existing = await _context.Banks.Where(item => item.CompanyId == companyId)
            .Select(item => new { item.Name, item.SwiftCode })
            .ToListAsync(cancellationToken);
        var names = existing.Select(item => item.Name.ToLowerInvariant()).ToHashSet();
        var swifts = existing.Where(item => item.SwiftCode != null).Select(item => item.SwiftCode!).ToHashSet();

        var imported = 0;
        var skipped = 0;
        foreach (var item in DefaultBankCatalog.Banks)
        {
            if (!names.Add(item.Name.ToLowerInvariant()) || (item.SwiftCode is not null && !swifts.Add(item.SwiftCode)))
            {
                skipped++;
                continue;
            }

            _context.Banks.Add(new Bank
            {
                CompanyId = companyId,
                Code = await NumberSeriesBook.NextAsync(_context, companyId, "Bank", cancellationToken),
                Name = item.Name,
                SwiftCode = item.SwiftCode,
                CardCategoryId = category.Id,
                IsActive = item.IsActive
            });
            // Seri sırası ilk çağrıda henüz kaydedilmemiş olabilir; her bankadan sonra kaydet.
            await _context.SaveChangesAsync(cancellationToken);
            imported++;
        }

        return new ImportBanksResultDto { Imported = imported, Skipped = skipped };
    }
}
