using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Finance.FinanceDocuments;
using Tasko.Application.Inventory;
using Tasko.Application.Inventory.StockEntries;
using Tasko.Application.Parties;
using Tasko.Application.Parties.Customers;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.StoreSales;

public record StoreSaleLineInput
{
    public int StockCardId { get; init; }

    public decimal Quantity { get; init; } = 1;

    /// <summary>KDV dahil birim fiyat; boşsa kartın mağaza fiyatı.</summary>
    public decimal? UnitPrice { get; init; }

    public string? Note { get; init; }
}

public record StoreSalePaymentInput
{
    public PaymentMethod Method { get; init; }

    public decimal Amount { get; init; }

    public int? CashAccountId { get; init; }

    public int? BankAccountId { get; init; }
}

public class StoreSaleSavedDto
{
    public int Id { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    public bool Posted { get; init; }
}

/// <summary>Satış fişini taslak kaydeder; <see cref="Complete"/> true ise aynı transaction'da işler (Satışı Tamamla).</summary>
[Authorize(Roles = RoleSets.StoreSales)]
public record SaveStoreSaleCommand : IRequest<StoreSaleSavedDto>
{
    public int? Id { get; init; }

    public DateOnly DocumentDate { get; init; }

    public int WarehouseId { get; init; }

    /// <summary>Boşsa satış Perakende Müşteri kartına yazılır; veresiye için zorunlu.</summary>
    public int? CustomerId { get; init; }

    public string? Description { get; init; }

    public List<StoreSaleLineInput> Lines { get; init; } = [];

    public List<StoreSalePaymentInput> Payments { get; init; } = [];

    public bool Complete { get; init; }
}

[Authorize(Roles = RoleSets.StoreSales)]
public record PostStoreSaleCommand(int Id) : IRequest;

[Authorize(Roles = RoleSets.StoreSales)]
public record DeleteStoreSaleCommand(int Id) : IRequest;

public class SaveStoreSaleCommandValidator : AbstractValidator<SaveStoreSaleCommand>
{
    public SaveStoreSaleCommandValidator()
    {
        RuleFor(v => v.DocumentDate).Must(date => date != default).WithMessage("Satış tarihi zorunludur.");
        RuleFor(v => v.WarehouseId).GreaterThan(0).WithMessage("Depo seçilmeli.");
        RuleFor(v => v.Description).MaximumLength(500);
        RuleFor(v => v.Lines).NotEmpty().WithMessage("Satışta en az bir satır olmalı.");
        RuleForEach(v => v.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.StockCardId).GreaterThan(0).WithMessage("Satırda kart seçilmeli.");
            line.RuleFor(l => l.Quantity).GreaterThan(0).WithMessage("Miktar sıfırdan büyük olmalı.")
                .PrecisionScale(18, 4, ignoreTrailingZeros: true).WithMessage("Miktar en fazla 4 ondalık olmalı.");
            line.RuleFor(l => l.UnitPrice).GreaterThanOrEqualTo(0).When(l => l.UnitPrice is not null).WithMessage("Fiyat negatif olamaz.")
                .PrecisionScale(18, 2, ignoreTrailingZeros: true).When(l => l.UnitPrice is not null).WithMessage("Fiyat en fazla 2 ondalık olmalı.");
            line.RuleFor(l => l.Note).MaximumLength(250);
        });
        RuleForEach(v => v.Payments).ChildRules(payment =>
        {
            payment.RuleFor(p => p.Method).Must(method => method is PaymentMethod.Cash or PaymentMethod.Card or PaymentMethod.Credit)
                .WithMessage("Ödeme nakit, kart veya veresiye olmalı.");
            payment.RuleFor(p => p.Amount).GreaterThan(0).WithMessage("Ödeme tutarı sıfırdan büyük olmalı.")
                .PrecisionScale(18, 2, ignoreTrailingZeros: true).WithMessage("Ödeme en fazla 2 ondalık olmalı.");
        });
        RuleFor(v => v.Payments).NotEmpty().When(v => v.Complete).WithMessage("Satışı tamamlamak için ödeme girin.");
    }
}

public class SaveStoreSaleCommandHandler : IRequestHandler<SaveStoreSaleCommand, StoreSaleSavedDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IStockPostingService _stockPosting;
    private readonly IPartyLedgerService _ledger;
    private readonly IFinancePostingService _financePosting;

    public SaveStoreSaleCommandHandler(
        IApplicationDbContext context, IStockPostingService stockPosting, IPartyLedgerService ledger, IFinancePostingService financePosting)
    {
        _context = context;
        _stockPosting = stockPosting;
        _ledger = ledger;
        _financePosting = financePosting;
    }

    public async Task<StoreSaleSavedDto> Handle(SaveStoreSaleCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        StockDocument? sale = null;
        await _context.ExecuteInTransactionAsync(async token =>
        {
            sale = await BuildAsync(companyId, request, token);
            await _context.SaveChangesAsync(token);
            if (request.Complete)
            {
                await StoreSalePosting.PostAsync(_context, _stockPosting, _ledger, _financePosting, sale, token);
                await StoreSaleSaving.SaveAsync(_context, token);
            }
        }, cancellationToken);

        return new StoreSaleSavedDto { Id = sale!.Id, DocumentNo = sale.DocumentNo, Posted = sale.Status == DocumentStatus.Posted };
    }

    private async Task<StockDocument> BuildAsync(int companyId, SaveStoreSaleCommand request, CancellationToken cancellationToken)
    {
        var failures = new List<ValidationFailure>();

        if (!await _context.Warehouses.AnyAsync(w => w.Id == request.WarehouseId && w.CompanyId == companyId, cancellationToken))
        {
            failures.Add(new ValidationFailure(nameof(request.WarehouseId), "Depo bulunamadı."));
        }

        int customerId;
        if (request.CustomerId is int selected and > 0)
        {
            var customer = await _context.Customers.AsNoTracking()
                .SingleOrDefaultAsync(c => c.Id == selected && c.CompanyId == companyId, cancellationToken);
            if (customer is null || (!customer.IsActive && !customer.IsRetailDefault))
            {
                failures.Add(new ValidationFailure(nameof(request.CustomerId), "Müşteri bulunamadı veya pasif."));
            }

            customerId = selected;
            if (customer?.IsRetailDefault == true && request.Payments.Any(p => p.Method == PaymentMethod.Credit))
            {
                failures.Add(new ValidationFailure(nameof(request.CustomerId), "Veresiye satışta müşteri seçilmeli."));
            }
        }
        else
        {
            if (request.Payments.Any(p => p.Method == PaymentMethod.Credit))
            {
                failures.Add(new ValidationFailure(nameof(request.CustomerId), "Veresiye satışta müşteri seçilmeli."));
            }

            customerId = 0;
        }

        var cardIds = request.Lines.Select(line => line.StockCardId).Distinct().ToList();
        var cards = await _context.StockCards.AsNoTracking()
            .Where(card => card.CompanyId == companyId && cardIds.Contains(card.Id))
            .ToDictionaryAsync(card => card.Id, cancellationToken);
        foreach (var missingId in cardIds.Where(cardId => !cards.TryGetValue(cardId, out var card) || !card.IsActive))
        {
            failures.Add(new ValidationFailure(nameof(request.Lines), $"Stok/hizmet kartı bulunamadı veya pasif (#{missingId})."));
        }

        var cashIds = request.Payments.Where(p => p.CashAccountId is not null).Select(p => p.CashAccountId!.Value).Distinct().ToList();
        var validCash = await _context.CashAccounts.AsNoTracking()
            .Where(c => c.CompanyId == companyId && c.IsActive && c.AccountType == CashAccountType.Cash && cashIds.Contains(c.Id))
            .Select(c => c.Id).ToListAsync(cancellationToken);
        failures.AddRange(cashIds.Except(validCash).Select(id =>
            new ValidationFailure(nameof(request.Payments), $"Nakit kasa bulunamadı veya pasif (#{id}).")));

        var bankIds = request.Payments.Where(p => p.BankAccountId is not null).Select(p => p.BankAccountId!.Value).Distinct().ToList();
        var validBanks = await _context.BankAccounts.AsNoTracking()
            .Where(b => b.CompanyId == companyId && b.IsActive && bankIds.Contains(b.Id))
            .Select(b => b.Id).ToListAsync(cancellationToken);
        failures.AddRange(bankIds.Except(validBanks).Select(id =>
            new ValidationFailure(nameof(request.Payments), $"Banka hesabı bulunamadı veya pasif (#{id}).")));

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        StockDocument sale;
        if (request.Id is int id)
        {
            var existing = await _context.StockDocuments
                .Include(d => d.Lines)
                .Include(d => d.Payments)
                .SingleOrDefaultAsync(d => d.Id == id && d.CompanyId == companyId && d.DocumentType == StockDocumentType.StoreSale, cancellationToken);
            Guard.Against.NotFound(id, existing);
            if (existing.Status == DocumentStatus.Posted)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.Id), "İşlenmiş satış değiştirilemez.")]);
            }

            sale = existing;
            sale.DocumentDate = request.DocumentDate;
            sale.WarehouseId = request.WarehouseId;
            sale.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
            sale.Lines.Clear();
            sale.Payments.Clear();
        }
        else
        {
            var number = await DocumentNumbers.NextAsync(_context, companyId, StockDocumentType.StoreSale, cancellationToken);
            sale = StockDocument.CreateDraft(companyId, StockDocumentType.StoreSale, number, request.DocumentDate, request.WarehouseId,
                string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim());
            _context.StockDocuments.Add(sale);
        }

        if (customerId == 0)
        {
            var retail = await RetailCustomer.EnsureAsync(_context, companyId, cancellationToken);
            if (retail.Id == 0)
            {
                await _context.SaveChangesAsync(cancellationToken);
            }

            customerId = retail.Id;
        }

        sale.CustomerId = customerId;
        try
        {
            foreach (var line in request.Lines)
            {
                var card = cards[line.StockCardId];
                var isService = card.CardType == StockCardType.Service;
                sale.AddLine(card.Id, line.Quantity, unitCost: 0, unitPrice: line.UnitPrice ?? card.StorePrice,
                    note: line.Note, isService: isService, vatRate: card.SalesVatRate);
            }

            foreach (var payment in request.Payments)
            {
                sale.AddSalePayment(payment.Method, payment.Amount, payment.CashAccountId, payment.BankAccountId);
            }

            if (request.Complete)
            {
                sale.EnsureSalePayments();
            }
        }
        catch (DocumentPostingException ex)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Payments), ex.Message)]);
        }

        await StoreSaleCosts.RefreshAsync(_context, sale, cancellationToken);
        return sale;
    }
}

public class PostStoreSaleCommandHandler : IRequestHandler<PostStoreSaleCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly IStockPostingService _stockPosting;
    private readonly IPartyLedgerService _ledger;
    private readonly IFinancePostingService _financePosting;

    public PostStoreSaleCommandHandler(
        IApplicationDbContext context, IStockPostingService stockPosting, IPartyLedgerService ledger, IFinancePostingService financePosting)
    {
        _context = context;
        _stockPosting = stockPosting;
        _ledger = ledger;
        _financePosting = financePosting;
    }

    public async Task Handle(PostStoreSaleCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        await _context.ExecuteInTransactionAsync(async token =>
        {
            var sale = await _context.StockDocuments
                .Include(d => d.Lines)
                .Include(d => d.Payments)
                .SingleOrDefaultAsync(d => d.Id == request.Id && d.CompanyId == companyId && d.DocumentType == StockDocumentType.StoreSale, token);
            Guard.Against.NotFound(request.Id, sale);

            var customer = await _context.Customers.AsNoTracking().SingleAsync(c => c.Id == sale.CustomerId, token);
            if (customer.IsRetailDefault && sale.Payments.Any(p => p.Method == PaymentMethod.Credit))
            {
                throw new ValidationException([new ValidationFailure(nameof(sale.CustomerId), "Veresiye satışta müşteri seçilmeli.")]);
            }

            await StoreSalePosting.PostAsync(_context, _stockPosting, _ledger, _financePosting, sale, token);
            await StoreSaleSaving.SaveAsync(_context, token);
        }, cancellationToken);
    }
}

public class DeleteStoreSaleCommandHandler : IRequestHandler<DeleteStoreSaleCommand>
{
    private readonly IApplicationDbContext _context;

    public DeleteStoreSaleCommandHandler(IApplicationDbContext context) => _context = context;

    public async Task Handle(DeleteStoreSaleCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var sale = await _context.StockDocuments
            .SingleOrDefaultAsync(d => d.Id == request.Id && d.CompanyId == companyId && d.DocumentType == StockDocumentType.StoreSale, cancellationToken);
        Guard.Against.NotFound(request.Id, sale);
        if (sale.Status == DocumentStatus.Posted)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Id), "İşlenmiş satış silinemez. İade Sprint 9'da gelir.")]);
        }

        _context.StockDocuments.Remove(sale);
        await _context.SaveChangesAsync(cancellationToken);
    }
}

internal static class StoreSaleSaving
{
    /// <summary>Stok bakiyesi eşzamanlı değiştiyse kullanıcıya anlaşılır mesaj döner.</summary>
    public static async Task SaveAsync(IApplicationDbContext context, CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ValidationException([new ValidationFailure("Status", "Stok başka bir işlemle değişti. Yeniden deneyin.")]);
        }
    }
}
