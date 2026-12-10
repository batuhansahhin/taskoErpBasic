using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Enums;

namespace Tasko.Application.Reports.Queries.GetCustomerExtract;

[Authorize(Roles = RoleSets.Finance)]
public record GetCustomerExtractQuery : IRequest<CustomerExtractDto>
{
    public int CustomerId { get; init; }

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }
}

public class GetCustomerExtractQueryValidator : AbstractValidator<GetCustomerExtractQuery>
{
    public GetCustomerExtractQueryValidator()
    {
        RuleFor(query => query.CustomerId).GreaterThan(0).WithMessage("Müşteri seçin.");
        RuleFor(query => query).Must(query => query.From is null || query.To is null || query.From <= query.To)
            .WithMessage("Başlangıç tarihi bitişten sonra olamaz.");
    }
}

public class CustomerExtractDto
{
    public int CustomerId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public decimal OpeningBalance { get; init; }

    public decimal ClosingBalance { get; init; }

    public IReadOnlyList<CustomerExtractLineDto> Lines { get; init; } = [];
}

public class CustomerExtractLineDto
{
    public DateOnly TransactionDate { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    public CustomerLedgerEntryType EntryType { get; init; }

    public string EntryTitle { get; init; } = string.Empty;

    public decimal Debit { get; init; }

    public decimal Credit { get; init; }

    public decimal Balance { get; init; }
}

public class GetCustomerExtractQueryHandler : IRequestHandler<GetCustomerExtractQuery, CustomerExtractDto>
{
    private readonly IApplicationDbContext _context;

    public GetCustomerExtractQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<CustomerExtractDto> Handle(GetCustomerExtractQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var customer = await _context.Customers.AsNoTracking()
            .Where(item => item.Id == request.CustomerId && item.CompanyId == companyId)
            .Select(item => new { item.Id, item.Code, item.Name })
            .SingleOrDefaultAsync(cancellationToken);
        Guard.Against.NotFound(request.CustomerId, customer);

        var entries = await _context.CustomerLedgerEntries.AsNoTracking()
            .Where(entry => entry.CompanyId == companyId && entry.CustomerId == customer.Id)
            .OrderBy(entry => entry.TransactionDate)
            .ThenBy(entry => entry.Id)
            .Select(entry => new
            {
                entry.TransactionDate,
                entry.DocumentNo,
                entry.EntryType,
                entry.Amount,
                StockType = entry.StockDocument != null ? (StockDocumentType?)entry.StockDocument.DocumentType : null,
                FinanceType = entry.FinanceDocument != null ? (FinanceDocumentType?)entry.FinanceDocument.DocumentType : null
            })
            .ToListAsync(cancellationToken);

        var opening = request.From is DateOnly from
            ? entries.Where(entry => entry.TransactionDate < from).Sum(entry => entry.Amount)
            : 0m;
        var window = entries.Where(entry =>
            (request.From is null || entry.TransactionDate >= request.From)
            && (request.To is null || entry.TransactionDate <= request.To));

        var balance = opening;
        var lines = new List<CustomerExtractLineDto>();
        foreach (var entry in window)
        {
            balance += entry.Amount;
            lines.Add(new CustomerExtractLineDto
            {
                TransactionDate = entry.TransactionDate,
                DocumentNo = entry.DocumentNo ?? string.Empty,
                EntryType = entry.EntryType,
                EntryTitle = LedgerEntryTitles.For(entry.StockType, entry.FinanceType, Title(entry.EntryType)),
                Debit = entry.Amount > 0 ? entry.Amount : 0m,
                Credit = entry.Amount < 0 ? -entry.Amount : 0m,
                Balance = balance
            });
        }

        return new CustomerExtractDto
        {
            CustomerId = customer.Id,
            Code = customer.Code,
            Name = customer.Name,
            OpeningBalance = opening,
            ClosingBalance = balance,
            Lines = lines
        };
    }

    private static string Title(CustomerLedgerEntryType type) => type switch
    {
        CustomerLedgerEntryType.CreditSale => "Veresiye satış",
        CustomerLedgerEntryType.Collection => "Tahsilat",
        CustomerLedgerEntryType.ReturnCredit => "İade",
        CustomerLedgerEntryType.OpeningBalance => "Devir",
        CustomerLedgerEntryType.FinanceDocument => "Finans fişi",
        _ => type.ToString()
    };
}
