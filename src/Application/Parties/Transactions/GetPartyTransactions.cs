using System.Text.Json.Serialization;
using FluentValidation.Results;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Parties.Transactions;

/// <summary>Cari Hareket Listesi'nde hangi defterin okunacağı.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PartyTransactionParty
{
    Customer = 1,
    Supplier = 2
}

/// <summary>Müşteri ve tedarikçi defterlerini tek listede, Borç/Alacak yönüyle döner. Salt okunur.</summary>
[Authorize(Roles = RoleSets.PartiesRead)]
public record GetPartyTransactionsQuery(DateOnly? DateFrom, DateOnly? DateTo, PartyTransactionParty? Party) : IRequest<IReadOnlyList<PartyTransactionDto>>;

public class PartyTransactionDto
{
    /// <summary>Liste anahtarı: "C-12" / "S-7".</summary>
    public string Key { get; init; } = string.Empty;

    public DateOnly TransactionDate { get; init; }

    public PartyTransactionParty Party { get; init; }

    public int PartyId { get; init; }

    public string PartyCode { get; init; } = string.Empty;

    public string PartyName { get; init; } = string.Empty;

    public string Category { get; init; } = string.Empty;

    public string? DocumentNo { get; init; }

    public PaymentMethod? PaymentMethod { get; init; }

    public decimal Debit { get; init; }

    public decimal Credit { get; init; }

    public string? Note { get; init; }
}

public class GetPartyTransactionsQueryHandler : IRequestHandler<GetPartyTransactionsQuery, IReadOnlyList<PartyTransactionDto>>
{
    /// <summary>Büyük defterde ekran donmasın diye tek sorguda en fazla bir yıllık aralık.</summary>
    public const int MaxRangeDays = 366;

    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;

    public GetPartyTransactionsQueryHandler(IApplicationDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<PartyTransactionDto>> Handle(GetPartyTransactionsQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var to = request.DateTo ?? today;
        var from = request.DateFrom ?? new DateOnly(to.Year, 1, 1);
        if (from > to)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.DateFrom), "Başlangıç tarihi bitişten sonra olamaz.")]);
        }

        if (to.DayNumber - from.DayNumber >= MaxRangeDays)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.DateTo), "Tarih aralığı en fazla 1 yıl olabilir.")]);
        }

        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var rows = new List<PartyTransactionDto>();

        if (request.Party is null or PartyTransactionParty.Customer)
        {
            var entries = await _context.CustomerLedgerEntries
                .AsNoTracking()
                .Where(entry => entry.CompanyId == companyId && entry.TransactionDate >= from && entry.TransactionDate <= to)
                .Select(entry => new
                {
                    entry.Id,
                    entry.TransactionDate,
                    entry.EntryType,
                    entry.Amount,
                    entry.PaymentMethod,
                    entry.DocumentNo,
                    entry.Note,
                    entry.CustomerId,
                    entry.Customer.Code,
                    entry.Customer.Name
                })
                .ToListAsync(cancellationToken);

            rows.AddRange(entries.Select(entry =>
            {
                var (debit, credit) = PartyLedgerDirection.Customer(entry.Amount);
                return new PartyTransactionDto
                {
                    Key = $"C-{entry.Id}",
                    TransactionDate = entry.TransactionDate,
                    Party = PartyTransactionParty.Customer,
                    PartyId = entry.CustomerId,
                    PartyCode = entry.Code,
                    PartyName = entry.Name,
                    Category = PartyLedgerDirection.Category(entry.EntryType),
                    DocumentNo = entry.DocumentNo,
                    PaymentMethod = entry.PaymentMethod,
                    Debit = debit,
                    Credit = credit,
                    Note = entry.Note
                };
            }));
        }

        if (request.Party is null or PartyTransactionParty.Supplier)
        {
            var entries = await _context.SupplierLedgerEntries
                .AsNoTracking()
                .Where(entry => entry.CompanyId == companyId && entry.TransactionDate >= from && entry.TransactionDate <= to)
                .Select(entry => new
                {
                    entry.Id,
                    entry.TransactionDate,
                    entry.EntryType,
                    entry.Amount,
                    entry.PaymentMethod,
                    entry.DocumentNo,
                    entry.Note,
                    entry.SupplierId,
                    entry.Supplier.Code,
                    entry.Supplier.Name
                })
                .ToListAsync(cancellationToken);

            rows.AddRange(entries.Select(entry =>
            {
                var (debit, credit) = PartyLedgerDirection.Supplier(entry.Amount);
                return new PartyTransactionDto
                {
                    Key = $"S-{entry.Id}",
                    TransactionDate = entry.TransactionDate,
                    Party = PartyTransactionParty.Supplier,
                    PartyId = entry.SupplierId,
                    PartyCode = entry.Code,
                    PartyName = entry.Name,
                    Category = PartyLedgerDirection.Category(entry.EntryType),
                    DocumentNo = entry.DocumentNo,
                    PaymentMethod = entry.PaymentMethod,
                    Debit = debit,
                    Credit = credit,
                    Note = entry.Note
                };
            }));
        }

        return rows
            .OrderByDescending(row => row.TransactionDate)
            .ThenBy(row => row.PartyCode, StringComparer.Ordinal)
            .ThenBy(row => row.Key, StringComparer.Ordinal)
            .ToList();
    }
}
