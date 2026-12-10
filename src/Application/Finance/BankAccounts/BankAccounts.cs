using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Finance.Banks;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Finance;
using Tasko.Domain.Inventory;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Finance.BankAccounts;

public class BankAccountDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public int BankId { get; init; }

    public string BankName { get; init; } = string.Empty;

    public string? SwiftCode { get; init; }

    public string? BranchName { get; init; }

    public string Iban { get; init; } = string.Empty;

    public BankAccountType AccountType { get; init; }

    public DateOnly? MaturityDate { get; init; }

    public decimal? OverdraftLimit { get; init; }

    public int? CardCategoryId { get; init; }

    public string? CategoryCode { get; init; }

    public string? CategoryName { get; init; }

    public bool IsEDocument { get; init; }

    public string? Description { get; init; }

    public bool IsActive { get; init; }

    /// <summary>Hareket görmüş hesap: tip, IBAN ve banka değişmez, hesap silinmez.</summary>
    public bool IsLocked { get; init; }

    /// <summary>İşlenmiş finans fişi satırlarının borç − alacak toplamı.</summary>
    public decimal Balance { get; init; }
}

public class BankOptionDto
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string? SwiftCode { get; init; }
}

public class AccountCategoryOptionDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    /// <summary>Bu kategoride açılacak hesabın kodu (kategori kodu + sıra).</summary>
    public string NextAccountCode { get; init; } = string.Empty;
}

public class BankAccountFormDto
{
    public IReadOnlyList<BankOptionDto> Banks { get; init; } = [];

    public IReadOnlyList<AccountCategoryOptionDto> Categories { get; init; } = [];

    /// <summary>Yeni hesapta ön seçili kategori (102.01 Vadesiz); kullanıcı boşaltabilir.</summary>
    public int? DefaultCategoryId { get; init; }

    /// <summary>Kategori boş bırakılırsa üretilecek kod (102.01 sırası).</summary>
    public string UncategorizedNextCode { get; init; } = string.Empty;
}

internal static class BankAccountLock
{
    public static async Task<HashSet<int>> LockedIdsAsync(IApplicationDbContext context, int companyId, CancellationToken cancellationToken)
    {
        var ids = await context.BankTransactions.AsNoTracking()
            .Where(tx => tx.CompanyId == companyId)
            .Select(tx => tx.BankAccountId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var locked = ids.ToHashSet();
        locked.UnionWith(await FinanceAccountBalances.UsedBankIdsAsync(context, companyId, cancellationToken));
        return locked;
    }
}

/// <summary>Hesap kodu: bankanın kategori kodu + dört haneli sıra (102.01-0001); sıra kategori başınadır.</summary>
internal static class BankAccountNumbers
{
    private static string Key(string categoryCode) => $"BankAccount:{categoryCode}";

    public static async Task<string> NextAsync(IApplicationDbContext context, int companyId, string categoryCode, CancellationToken cancellationToken)
    {
        var key = Key(categoryCode);
        var sequence = await context.NumberSequences
            .SingleOrDefaultAsync(item => item.CompanyId == companyId && item.DocumentType == key, cancellationToken);
        if (sequence is null)
        {
            sequence = new NumberSequence { CompanyId = companyId, DocumentType = key, LastNumber = 0 };
            context.NumberSequences.Add(sequence);
        }

        sequence.LastNumber++;
        return StockCardCodes.Format(categoryCode, sequence.LastNumber);
    }

    public static async Task<string> PeekAsync(IApplicationDbContext context, int companyId, string categoryCode, CancellationToken cancellationToken)
    {
        var key = Key(categoryCode);
        var last = await context.NumberSequences.AsNoTracking()
            .Where(item => item.CompanyId == companyId && item.DocumentType == key)
            .Select(item => item.LastNumber)
            .SingleOrDefaultAsync(cancellationToken);
        return StockCardCodes.Format(categoryCode, last + 1);
    }
}

internal static class BankAccountMapper
{
    public static BankAccountDto ToDto(BankAccount account, bool isLocked, decimal balance = 0m) => new()
    {
        Id = account.Id,
        Code = account.Code,
        Name = account.Name,
        BankId = account.BankId,
        BankName = account.Bank.Name,
        SwiftCode = account.Bank.SwiftCode,
        BranchName = account.BranchName,
        Iban = account.Iban,
        AccountType = account.AccountType,
        MaturityDate = account.MaturityDate,
        OverdraftLimit = account.OverdraftLimit,
        CardCategoryId = account.CardCategoryId,
        CategoryCode = account.CardCategory?.Code,
        CategoryName = account.CardCategory?.Name,
        IsEDocument = account.IsEDocument,
        Description = account.Description,
        IsActive = account.IsActive,
        IsLocked = isLocked,
        Balance = balance
    };
}

[Authorize(Roles = RoleSets.Finance)]
public record GetBankAccountsQuery : IRequest<IReadOnlyList<BankAccountDto>>;

public class GetBankAccountsQueryHandler : IRequestHandler<GetBankAccountsQuery, IReadOnlyList<BankAccountDto>>
{
    private readonly IApplicationDbContext _context;

    public GetBankAccountsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<BankAccountDto>> Handle(GetBankAccountsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var locked = await BankAccountLock.LockedIdsAsync(_context, companyId, cancellationToken);
        var balances = await FinanceAccountBalances.BankAsync(_context, companyId, cancellationToken);
        var accounts = await _context.BankAccounts.AsNoTracking()
            .Include(item => item.Bank)
            .Include(item => item.CardCategory)
            .Where(item => item.CompanyId == companyId)
            .OrderBy(item => item.Code)
            .ToListAsync(cancellationToken);
        return accounts.Select(item => BankAccountMapper.ToDto(item, locked.Contains(item.Id), balances.GetValueOrDefault(item.Id))).ToList();
    }
}

[Authorize(Roles = RoleSets.Finance)]
public record GetBankAccountFormQuery : IRequest<BankAccountFormDto>;

public class GetBankAccountFormQueryHandler : IRequestHandler<GetBankAccountFormQuery, BankAccountFormDto>
{
    private readonly IApplicationDbContext _context;

    public GetBankAccountFormQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<BankAccountFormDto> Handle(GetBankAccountFormQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var banks = await _context.Banks.AsNoTracking()
            .Where(item => item.CompanyId == companyId && item.IsActive)
            .OrderBy(item => item.Name)
            .Select(item => new BankOptionDto { Id = item.Id, Name = item.Name, SwiftCode = item.SwiftCode })
            .ToListAsync(cancellationToken);
        var categories = await BankCategoryBook.EnsureAsync(_context, companyId, cancellationToken);
        var options = new List<AccountCategoryOptionDto>();
        foreach (var category in categories)
        {
            options.Add(new AccountCategoryOptionDto
            {
                Id = category.Id,
                Code = category.Code,
                Name = category.Name,
                NextAccountCode = await BankAccountNumbers.PeekAsync(_context, companyId, category.Code, cancellationToken)
            });
        }

        return new BankAccountFormDto
        {
            Banks = banks,
            Categories = options,
            DefaultCategoryId = categories.FirstOrDefault(item => item.Code == BankCategoryBook.DefaultCode)?.Id,
            UncategorizedNextCode = await BankAccountNumbers.PeekAsync(_context, companyId, BankCategoryBook.DefaultCode, cancellationToken)
        };
    }
}

[Authorize(Roles = RoleSets.Finance)]
public record SaveBankAccountCommand : IRequest<BankAccountDto>
{
    public int? Id { get; init; }

    /// <summary>Yeni hesapta boş bırakılır; kod bankanın kategorisinden ERP üretir. Değiştirmede zorunludur.</summary>
    public string? Code { get; init; }

    public string Name { get; init; } = string.Empty;

    public int? BankId { get; init; }

    /// <summary>İsteğe bağlı hesap kategorisi; boşsa kod 102.01 sırasından üretilir.</summary>
    public int? CardCategoryId { get; init; }

    public string? BranchName { get; init; }

    public string Iban { get; init; } = string.Empty;

    /// <summary>Zorunlu seçim: Vadesiz, Vadeli veya Kredili Mevduat.</summary>
    public BankAccountType? AccountType { get; init; }

    /// <summary>Yalnız vadeli hesapta kullanılır (isteğe bağlı).</summary>
    public DateOnly? MaturityDate { get; init; }

    /// <summary>Kredili mevduat hesabında zorunlu, TL.</summary>
    public decimal? OverdraftLimit { get; init; }

    public bool IsEDocument { get; init; }

    public string? Description { get; init; }

    public bool IsActive { get; init; } = true;
}

public class SaveBankAccountCommandValidator : AbstractValidator<SaveBankAccountCommand>
{
    public SaveBankAccountCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().WithMessage("Hesap adı zorunludur.").MaximumLength(200);
        RuleFor(command => command.BankId).NotNull().WithMessage("Banka seçilmelidir.");
        RuleFor(command => command.BranchName).MaximumLength(120);
        RuleFor(command => command.Iban)
            .NotEmpty().WithMessage("IBAN zorunludur.")
            .Must(IbanRules.IsValid).WithMessage("IBAN geçersiz: TR ile başlamalı, 26 karakter olmalı ve kontrol hanesi tutmalı.");
        RuleFor(command => command.AccountType)
            .NotNull().WithMessage("Hesap tipi seçilmelidir.")
            .IsInEnum().WithMessage("Hesap tipi geçersiz.");
        RuleFor(command => command.OverdraftLimit)
            .NotNull().WithMessage("Kredili mevduat için limit zorunludur.")
            .GreaterThan(0m).WithMessage("Limit sıfırdan büyük olmalıdır.")
            .When(command => command.AccountType == BankAccountType.Credit);
        RuleFor(command => command.Code).MaximumLength(32);
        RuleFor(command => command.Code).NotEmpty().When(command => command.Id is not null).WithMessage("Hesap kodu zorunludur.");
        RuleFor(command => command.Description).MaximumLength(500);
    }
}

public class SaveBankAccountCommandHandler : IRequestHandler<SaveBankAccountCommand, BankAccountDto>
{
    private readonly IApplicationDbContext _context;

    public SaveBankAccountCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<BankAccountDto> Handle(SaveBankAccountCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var locked = await BankAccountLock.LockedIdsAsync(_context, companyId, cancellationToken);
        var iban = IbanRules.Normalize(request.Iban);
        var type = request.AccountType!.Value;
        var bank = await _context.Banks
            .SingleOrDefaultAsync(item => item.Id == request.BankId && item.CompanyId == companyId, cancellationToken)
            ?? throw new ValidationException([new ValidationFailure(nameof(request.BankId), "Seçilen banka bulunamadı.")]);
        CardCategory? category = null;
        if (request.CardCategoryId is int categoryId)
        {
            var categories = await BankCategoryBook.EnsureAsync(_context, companyId, cancellationToken);
            category = categories.SingleOrDefault(item => item.Id == categoryId)
                ?? throw new ValidationException([new ValidationFailure(nameof(request.CardCategoryId), "Seçilen kategori bulunamadı.")]);
        }

        BankAccount account;
        if (request.Id is int id)
        {
            var existing = await _context.BankAccounts.SingleOrDefaultAsync(
                item => item.Id == id && item.CompanyId == companyId,
                cancellationToken);
            Guard.Against.NotFound(id, existing);
            account = existing;
            if (locked.Contains(account.Id) && (account.AccountType != type || account.Iban != iban || account.BankId != bank.Id))
            {
                throw new ValidationException([new ValidationFailure(nameof(request.Iban), "Hareket görmüş hesabın tipi, IBAN'ı ve bankası değiştirilemez.")]);
            }

            if (account.BankId != bank.Id && !bank.IsActive)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.BankId), "Pasif banka seçilemez.")]);
            }

            var code = request.Code!.Trim();
            await EnsureUniqueAsync(companyId, code, iban, account.Id, cancellationToken);
            account.Code = code;
        }
        else
        {
            if (!bank.IsActive)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.BankId), "Pasif banka seçilemez.")]);
            }

            account = new BankAccount
            {
                CompanyId = companyId,
                Code = await BankAccountNumbers.NextAsync(_context, companyId, category?.Code ?? BankCategoryBook.DefaultCode, cancellationToken)
            };
            await EnsureUniqueAsync(companyId, account.Code, iban, 0, cancellationToken);
            _context.BankAccounts.Add(account);
        }

        account.Name = request.Name.Trim();
        account.BankId = bank.Id;
        account.Bank = bank;
        account.CardCategoryId = category?.Id;
        account.CardCategory = category;
        account.BranchName = string.IsNullOrWhiteSpace(request.BranchName) ? null : request.BranchName.Trim();
        account.Iban = iban;
        account.AccountType = type;
        account.MaturityDate = type == BankAccountType.Savings ? request.MaturityDate : null;
        account.OverdraftLimit = type == BankAccountType.Credit ? request.OverdraftLimit : null;
        account.IsEDocument = request.IsEDocument;
        account.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        account.IsActive = request.IsActive;

        await _context.SaveChangesAsync(cancellationToken);
        return BankAccountMapper.ToDto(account, locked.Contains(account.Id));
    }

    private async Task EnsureUniqueAsync(int companyId, string code, string iban, int exceptId, CancellationToken cancellationToken)
    {
        var duplicateCode = await _context.BankAccounts.AnyAsync(
            item => item.CompanyId == companyId && item.Code == code && item.Id != exceptId,
            cancellationToken);
        if (duplicateCode)
        {
            throw new ValidationException([new ValidationFailure(nameof(SaveBankAccountCommand.Code), "Hesap kodu zaten var.")]);
        }

        var duplicateIban = await _context.BankAccounts.AnyAsync(
            item => item.CompanyId == companyId && item.Iban == iban && item.Id != exceptId,
            cancellationToken);
        if (duplicateIban)
        {
            throw new ValidationException([new ValidationFailure(nameof(SaveBankAccountCommand.Iban), "Bu IBAN başka bir banka hesabında kayıtlı.")]);
        }
    }
}

[Authorize(Roles = RoleSets.Finance)]
public record DeleteBankAccountCommand(int Id) : IRequest;

public class DeleteBankAccountCommandHandler : IRequestHandler<DeleteBankAccountCommand>
{
    private readonly IApplicationDbContext _context;

    public DeleteBankAccountCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(DeleteBankAccountCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var account = await _context.BankAccounts.SingleOrDefaultAsync(
            item => item.Id == request.Id && item.CompanyId == companyId,
            cancellationToken);
        Guard.Against.NotFound(request.Id, account);

        var locked = await BankAccountLock.LockedIdsAsync(_context, companyId, cancellationToken);
        if (locked.Contains(account.Id))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Id), "Hareket görmüş hesap silinemez. Hesabı pasife alın.")]);
        }

        _context.BankAccounts.Remove(account);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
