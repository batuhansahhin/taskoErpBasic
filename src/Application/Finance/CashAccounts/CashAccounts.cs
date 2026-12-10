using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Numbering;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Finance.CashAccounts;

public class CashAccountDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public CashAccountType AccountType { get; init; }

    public string AccountCategory { get; init; } = string.Empty;

    public string? Description { get; init; }

    public bool IsActive { get; init; }

    /// <summary>Hareket görmüş kasa: tip değişmez, kart silinmez.</summary>
    public bool IsLocked { get; init; }

    /// <summary>İşlenmiş finans fişi satırlarının borç − alacak toplamı.</summary>
    public decimal Balance { get; init; }
}

public class CashAccountFormDto
{
    public string NextCode { get; init; } = string.Empty;

    public string AccountCategory { get; init; } = CashAccount.DefaultAccountCategory;
}

internal static class CashAccountLock
{
    /// <summary>Kasa kartının hareket görüp görmediği: bir finans fişi satırında kullanılmış olması.</summary>
    public static async Task<HashSet<int>> LockedIdsAsync(IApplicationDbContext context, int companyId, CancellationToken cancellationToken) =>
        (await FinanceAccountBalances.UsedCashIdsAsync(context, companyId, cancellationToken)).ToHashSet();
}

internal static class CashAccountMapper
{
    public static CashAccountDto ToDto(CashAccount account, bool isLocked, decimal balance = 0m) => new()
    {
        Id = account.Id,
        Code = account.Code,
        Name = account.Name,
        AccountType = account.AccountType,
        AccountCategory = account.AccountCategory,
        Description = account.Description,
        IsActive = account.IsActive,
        IsLocked = isLocked,
        Balance = balance
    };
}

[Authorize(Roles = RoleSets.Finance)]
public record GetCashAccountsQuery : IRequest<IReadOnlyList<CashAccountDto>>;

public class GetCashAccountsQueryHandler : IRequestHandler<GetCashAccountsQuery, IReadOnlyList<CashAccountDto>>
{
    private readonly IApplicationDbContext _context;

    public GetCashAccountsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<CashAccountDto>> Handle(GetCashAccountsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var locked = await CashAccountLock.LockedIdsAsync(_context, companyId, cancellationToken);
        var balances = await FinanceAccountBalances.CashAsync(_context, companyId, cancellationToken);
        var accounts = await _context.CashAccounts.AsNoTracking()
            .Where(item => item.CompanyId == companyId)
            .OrderBy(item => item.Code)
            .ToListAsync(cancellationToken);
        return accounts.Select(item => CashAccountMapper.ToDto(item, locked.Contains(item.Id), balances.GetValueOrDefault(item.Id))).ToList();
    }
}

[Authorize(Roles = RoleSets.Finance)]
public record GetCashAccountFormQuery : IRequest<CashAccountFormDto>;

public class GetCashAccountFormQueryHandler : IRequestHandler<GetCashAccountFormQuery, CashAccountFormDto>
{
    private readonly IApplicationDbContext _context;

    public GetCashAccountFormQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<CashAccountFormDto> Handle(GetCashAccountFormQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        return new CashAccountFormDto
        {
            NextCode = await NumberSeriesBook.PeekAsync(_context, companyId, "CashAccount", cancellationToken)
        };
    }
}

[Authorize(Roles = RoleSets.Finance)]
public record SaveCashAccountCommand : IRequest<CashAccountDto>
{
    public int? Id { get; init; }

    /// <summary>Yeni kartta boş bırakılır; kod kasa kartı serisinden gelir. Değiştirmede zorunludur.</summary>
    public string? Code { get; init; }

    public string Name { get; init; } = string.Empty;

    /// <summary>Zorunlu seçim ("Seçiniz" null gelir ve reddedilir).</summary>
    public CashAccountType? AccountType { get; init; }

    public string? Description { get; init; }

    public bool IsActive { get; init; } = true;
}

public class SaveCashAccountCommandValidator : AbstractValidator<SaveCashAccountCommand>
{
    public SaveCashAccountCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().WithMessage("Kasa adı zorunludur.").MaximumLength(200);
        RuleFor(command => command.AccountType)
            .NotNull().WithMessage("Kasa tipi seçilmelidir.")
            .IsInEnum().WithMessage("Kasa tipi Nakit veya Şirket Kredi Kartı olmalı.");
        RuleFor(command => command.Code).MaximumLength(32);
        RuleFor(command => command.Code).NotEmpty().When(command => command.Id is not null).WithMessage("Kasa kodu zorunludur.");
        RuleFor(command => command.Description).MaximumLength(500);
    }
}

public class SaveCashAccountCommandHandler : IRequestHandler<SaveCashAccountCommand, CashAccountDto>
{
    private readonly IApplicationDbContext _context;

    public SaveCashAccountCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<CashAccountDto> Handle(SaveCashAccountCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var locked = await CashAccountLock.LockedIdsAsync(_context, companyId, cancellationToken);
        var type = request.AccountType!.Value;
        CashAccount account;
        if (request.Id is int id)
        {
            var existing = await _context.CashAccounts.SingleOrDefaultAsync(
                item => item.Id == id && item.CompanyId == companyId,
                cancellationToken);
            Guard.Against.NotFound(id, existing);
            account = existing;
            if (locked.Contains(account.Id) && account.AccountType != type)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.AccountType), "Hareket görmüş kasanın tipi değiştirilemez. Bağlı fişler silinince kilit açılır.")]);
            }

            var code = request.Code!.Trim();
            await EnsureUniqueCodeAsync(companyId, code, account.Id, cancellationToken);
            account.Code = code;
        }
        else
        {
            account = new CashAccount
            {
                CompanyId = companyId,
                Code = await NumberSeriesBook.NextAsync(_context, companyId, "CashAccount", cancellationToken)
            };
            await EnsureUniqueCodeAsync(companyId, account.Code, 0, cancellationToken);
            _context.CashAccounts.Add(account);
        }

        account.Name = request.Name.Trim();
        account.AccountType = type;
        account.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        account.IsActive = request.IsActive;

        await _context.SaveChangesAsync(cancellationToken);
        return CashAccountMapper.ToDto(account, locked.Contains(account.Id));
    }

    private async Task EnsureUniqueCodeAsync(int companyId, string code, int exceptId, CancellationToken cancellationToken)
    {
        var duplicate = await _context.CashAccounts.AnyAsync(
            item => item.CompanyId == companyId && item.Code == code && item.Id != exceptId,
            cancellationToken);
        if (duplicate)
        {
            throw new ValidationException([new ValidationFailure(nameof(SaveCashAccountCommand.Code), "Kasa kodu zaten var.")]);
        }
    }
}

[Authorize(Roles = RoleSets.Finance)]
public record DeleteCashAccountCommand(int Id) : IRequest;

public class DeleteCashAccountCommandHandler : IRequestHandler<DeleteCashAccountCommand>
{
    private readonly IApplicationDbContext _context;

    public DeleteCashAccountCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(DeleteCashAccountCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var account = await _context.CashAccounts.SingleOrDefaultAsync(
            item => item.Id == request.Id && item.CompanyId == companyId,
            cancellationToken);
        Guard.Against.NotFound(request.Id, account);

        var locked = await CashAccountLock.LockedIdsAsync(_context, companyId, cancellationToken);
        if (locked.Contains(account.Id))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Id), "Hareket görmüş kasa silinemez. Kartı pasife alın.")]);
        }

        _context.CashAccounts.Remove(account);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
