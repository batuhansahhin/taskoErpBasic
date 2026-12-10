using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Numbering;
using Tasko.Domain.Entities;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Finance.ExpenseCards;

public class ExpenseCardDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string AccountCategory { get; init; } = string.Empty;

    public decimal PurchaseVatRate { get; init; }

    public string? Description { get; init; }

    public bool IsActive { get; init; }

    /// <summary>Masraf fişinde kullanılmış kart silinmez.</summary>
    public bool IsLocked { get; init; }
}

public class ExpenseCardFormDto
{
    public string NextCode { get; init; } = string.Empty;

    public string AccountCategory { get; init; } = ExpenseCard.DefaultAccountCategory;

    public IReadOnlyList<decimal> VatRates { get; init; } = ExpenseCardRules.VatRates;
}

internal static class ExpenseCardRules
{
    public static readonly decimal[] VatRates = [0m, 1m, 10m, 20m];

    public static ExpenseCardDto ToDto(ExpenseCard card, bool isLocked) => new()
    {
        Id = card.Id,
        Code = card.Code,
        Name = card.Name,
        AccountCategory = card.AccountCategory,
        PurchaseVatRate = card.PurchaseVatRate,
        Description = card.Description,
        IsActive = card.IsActive,
        IsLocked = isLocked
    };

    public static async Task<HashSet<int>> LockedIdsAsync(IApplicationDbContext context, int companyId, CancellationToken cancellationToken) =>
        (await FinanceAccountBalances.UsedExpenseIdsAsync(context, companyId, cancellationToken)).ToHashSet();
}

[Authorize(Roles = RoleSets.Finance)]
public record GetExpenseCardsQuery : IRequest<IReadOnlyList<ExpenseCardDto>>;

public class GetExpenseCardsQueryHandler : IRequestHandler<GetExpenseCardsQuery, IReadOnlyList<ExpenseCardDto>>
{
    private readonly IApplicationDbContext _context;

    public GetExpenseCardsQueryHandler(IApplicationDbContext context) => _context = context;

    public async Task<IReadOnlyList<ExpenseCardDto>> Handle(GetExpenseCardsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var locked = await ExpenseCardRules.LockedIdsAsync(_context, companyId, cancellationToken);
        var cards = await _context.ExpenseCards.AsNoTracking()
            .Where(card => card.CompanyId == companyId)
            .OrderBy(card => card.Code)
            .ToListAsync(cancellationToken);
        return cards.Select(card => ExpenseCardRules.ToDto(card, locked.Contains(card.Id))).ToList();
    }
}

[Authorize(Roles = RoleSets.Finance)]
public record GetExpenseCardFormQuery : IRequest<ExpenseCardFormDto>;

public class GetExpenseCardFormQueryHandler : IRequestHandler<GetExpenseCardFormQuery, ExpenseCardFormDto>
{
    private readonly IApplicationDbContext _context;

    public GetExpenseCardFormQueryHandler(IApplicationDbContext context) => _context = context;

    public async Task<ExpenseCardFormDto> Handle(GetExpenseCardFormQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        return new ExpenseCardFormDto
        {
            NextCode = await NumberSeriesBook.PeekAsync(_context, companyId, "ExpenseCard", cancellationToken)
        };
    }
}

[Authorize(Roles = RoleSets.Finance)]
public record SaveExpenseCardCommand : IRequest<ExpenseCardDto>
{
    public int? Id { get; init; }

    /// <summary>Yeni kartta boş bırakılır; kod masraf kartı serisinden (770-xxxx) gelir. Değiştirmede zorunludur.</summary>
    public string? Code { get; init; }

    public string Name { get; init; } = string.Empty;

    public decimal PurchaseVatRate { get; init; }

    public string? Description { get; init; }

    public bool IsActive { get; init; } = true;
}

public class SaveExpenseCardCommandValidator : AbstractValidator<SaveExpenseCardCommand>
{
    public SaveExpenseCardCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().WithMessage("Masraf kartı adı zorunludur.").MaximumLength(200);
        RuleFor(command => command.PurchaseVatRate)
            .Must(rate => ExpenseCardRules.VatRates.Contains(rate))
            .WithMessage("Alış KDV oranı 0, 1, 10 veya 20 olmalı.");
        RuleFor(command => command.Code).MaximumLength(32);
        RuleFor(command => command.Code).NotEmpty().When(command => command.Id is not null).WithMessage("Masraf kartı kodu zorunludur.");
        RuleFor(command => command.Description).MaximumLength(500);
    }
}

public class SaveExpenseCardCommandHandler : IRequestHandler<SaveExpenseCardCommand, ExpenseCardDto>
{
    private readonly IApplicationDbContext _context;

    public SaveExpenseCardCommandHandler(IApplicationDbContext context) => _context = context;

    public async Task<ExpenseCardDto> Handle(SaveExpenseCardCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var locked = await ExpenseCardRules.LockedIdsAsync(_context, companyId, cancellationToken);
        ExpenseCard card;
        if (request.Id is int id)
        {
            var existing = await _context.ExpenseCards.SingleOrDefaultAsync(item => item.Id == id && item.CompanyId == companyId, cancellationToken);
            Guard.Against.NotFound(id, existing);
            card = existing;
            var code = request.Code!.Trim();
            await EnsureUniqueCodeAsync(companyId, code, card.Id, cancellationToken);
            card.Code = code;
        }
        else
        {
            card = new ExpenseCard
            {
                CompanyId = companyId,
                Code = await NumberSeriesBook.NextAsync(_context, companyId, "ExpenseCard", cancellationToken)
            };
            await EnsureUniqueCodeAsync(companyId, card.Code, 0, cancellationToken);
            _context.ExpenseCards.Add(card);
        }

        card.Name = request.Name.Trim();
        card.PurchaseVatRate = request.PurchaseVatRate;
        card.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        card.IsActive = request.IsActive;

        await _context.SaveChangesAsync(cancellationToken);
        return ExpenseCardRules.ToDto(card, locked.Contains(card.Id));
    }

    private async Task EnsureUniqueCodeAsync(int companyId, string code, int exceptId, CancellationToken cancellationToken)
    {
        if (await _context.ExpenseCards.AnyAsync(item => item.CompanyId == companyId && item.Code == code && item.Id != exceptId, cancellationToken))
        {
            throw new ValidationException([new ValidationFailure(nameof(SaveExpenseCardCommand.Code), "Masraf kartı kodu zaten var.")]);
        }
    }
}

[Authorize(Roles = RoleSets.Finance)]
public record DeleteExpenseCardCommand(int Id) : IRequest;

public class DeleteExpenseCardCommandHandler : IRequestHandler<DeleteExpenseCardCommand>
{
    private readonly IApplicationDbContext _context;

    public DeleteExpenseCardCommandHandler(IApplicationDbContext context) => _context = context;

    public async Task Handle(DeleteExpenseCardCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var card = await _context.ExpenseCards.SingleOrDefaultAsync(item => item.Id == request.Id && item.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.Id, card);
        if ((await ExpenseCardRules.LockedIdsAsync(_context, companyId, cancellationToken)).Contains(card.Id))
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Id), "Hareket görmüş masraf kartı silinemez. Kartı pasife alın.")]);
        }

        _context.ExpenseCards.Remove(card);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
