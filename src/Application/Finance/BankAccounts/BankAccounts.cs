using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Numbering;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Finance;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Finance.BankAccounts;

public class BankAccountDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string BankName { get; init; } = string.Empty;

    public string? BranchName { get; init; }

    public string Iban { get; init; } = string.Empty;

    public BankAccountType AccountType { get; init; }

    public string AccountCategory { get; init; } = string.Empty;

    public bool IsEDocument { get; init; }

    public string? Description { get; init; }

    public bool IsActive { get; init; }

    /// <summary>Hareket görmüş banka: tip ve IBAN değişmez, banka silinmez.</summary>
    public bool IsLocked { get; init; }
}

public class BankAccountFormDto
{
    public string NextCode { get; init; } = string.Empty;

    public string AccountCategory { get; init; } = BankAccount.DefaultAccountCategory;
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
        return ids.ToHashSet();
    }
}

internal static class BankAccountMapper
{
    public static BankAccountDto ToDto(BankAccount account, bool isLocked) => new()
    {
        Id = account.Id,
        Code = account.Code,
        Name = account.Name,
        BankName = account.BankName,
        BranchName = account.BranchName,
        Iban = account.Iban,
        AccountType = account.AccountType,
        AccountCategory = account.AccountCategory,
        IsEDocument = account.IsEDocument,
        Description = account.Description,
        IsActive = account.IsActive,
        IsLocked = isLocked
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
        var accounts = await _context.BankAccounts.AsNoTracking()
            .Where(item => item.CompanyId == companyId)
            .OrderBy(item => item.Code)
            .ToListAsync(cancellationToken);
        return accounts.Select(item => BankAccountMapper.ToDto(item, locked.Contains(item.Id))).ToList();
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
        return new BankAccountFormDto
        {
            NextCode = await NumberSeriesBook.PeekAsync(_context, companyId, "BankAccount", cancellationToken)
        };
    }
}

[Authorize(Roles = RoleSets.Finance)]
public record SaveBankAccountCommand : IRequest<BankAccountDto>
{
    public int? Id { get; init; }

    /// <summary>Yeni kartta boş bırakılır; kod banka kartı serisinden gelir. Değiştirmede zorunludur.</summary>
    public string? Code { get; init; }

    public string Name { get; init; } = string.Empty;

    public string BankName { get; init; } = string.Empty;

    public string? BranchName { get; init; }

    public string Iban { get; init; } = string.Empty;

    /// <summary>Zorunlu seçim; Basic'te yalnız Vadesiz kabul edilir.</summary>
    public BankAccountType? AccountType { get; init; }

    public bool IsEDocument { get; init; }

    public string? Description { get; init; }

    public bool IsActive { get; init; } = true;
}

public class SaveBankAccountCommandValidator : AbstractValidator<SaveBankAccountCommand>
{
    public SaveBankAccountCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().WithMessage("Hesap adı zorunludur.").MaximumLength(200);
        RuleFor(command => command.BankName).NotEmpty().WithMessage("Banka adı zorunludur.").MaximumLength(120);
        RuleFor(command => command.BranchName).MaximumLength(120);
        RuleFor(command => command.Iban)
            .NotEmpty().WithMessage("IBAN zorunludur.")
            .Must(IbanRules.IsValid).WithMessage("IBAN geçersiz: TR ile başlamalı, 26 karakter olmalı ve kontrol hanesi tutmalı.");
        RuleFor(command => command.AccountType)
            .NotNull().WithMessage("Hesap tipi seçilmelidir.")
            .Equal(BankAccountType.Checking).WithMessage("Basic'te yalnız vadesiz hesap açılır.");
        RuleFor(command => command.Code).MaximumLength(32);
        RuleFor(command => command.Code).NotEmpty().When(command => command.Id is not null).WithMessage("Banka kodu zorunludur.");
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

        BankAccount account;
        if (request.Id is int id)
        {
            var existing = await _context.BankAccounts.SingleOrDefaultAsync(
                item => item.Id == id && item.CompanyId == companyId,
                cancellationToken);
            Guard.Against.NotFound(id, existing);
            account = existing;
            if (locked.Contains(account.Id) && (account.AccountType != type || account.Iban != iban))
            {
                throw new ValidationException([new ValidationFailure(nameof(request.Iban), "Hareket görmüş bankanın tipi ve IBAN'ı değiştirilemez.")]);
            }

            var code = request.Code!.Trim();
            await EnsureUniqueAsync(companyId, code, iban, account.Id, cancellationToken);
            account.Code = code;
        }
        else
        {
            account = new BankAccount
            {
                CompanyId = companyId,
                Code = await NumberSeriesBook.NextAsync(_context, companyId, "BankAccount", cancellationToken)
            };
            await EnsureUniqueAsync(companyId, account.Code, iban, 0, cancellationToken);
            _context.BankAccounts.Add(account);
        }

        account.Name = request.Name.Trim();
        account.BankName = request.BankName.Trim();
        account.BranchName = string.IsNullOrWhiteSpace(request.BranchName) ? null : request.BranchName.Trim();
        account.Iban = iban;
        account.AccountType = type;
        account.AccountCategory = BankAccount.DefaultAccountCategory;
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
            throw new ValidationException([new ValidationFailure(nameof(SaveBankAccountCommand.Code), "Banka kodu zaten var.")]);
        }

        var duplicateIban = await _context.BankAccounts.AnyAsync(
            item => item.CompanyId == companyId && item.Iban == iban && item.Id != exceptId,
            cancellationToken);
        if (duplicateIban)
        {
            throw new ValidationException([new ValidationFailure(nameof(SaveBankAccountCommand.Iban), "Bu IBAN başka bir banka kartında kayıtlı.")]);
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
            throw new ValidationException([new ValidationFailure(nameof(request.Id), "Hareket görmüş banka silinemez. Kartı pasife alın.")]);
        }

        _context.BankAccounts.Remove(account);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
