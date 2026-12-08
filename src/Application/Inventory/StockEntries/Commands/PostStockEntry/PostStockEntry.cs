using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;
using Tasko.Application.Inventory;
using Microsoft.EntityFrameworkCore;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Inventory.StockEntries.Commands.PostStockEntry;

[Authorize(Roles = RoleSets.StockMovements)]
public record PostStockEntryCommand(int Id) : IRequest;

public class PostStockEntryCommandHandler : IRequestHandler<PostStockEntryCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly IStockPostingService _stockPosting;

    public PostStockEntryCommandHandler(IApplicationDbContext context, IStockPostingService stockPosting)
    {
        _context = context;
        _stockPosting = stockPosting;
    }

    public async Task Handle(PostStockEntryCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);

        var document = await _context.StockDocuments
            .Include(d => d.Lines)
            .SingleOrDefaultAsync(d => d.Id == request.Id && d.CompanyId == companyId, cancellationToken);

        Guard.Against.NotFound(request.Id, document);

        if (document.Status == DocumentStatus.Posted)
        {
            throw new ValidationException([new ValidationFailure(nameof(document.Status), "Belge zaten işlendi.")]);
        }

        if (document.CustomerId is int customerId)
        {
            var amount = -decimal.Round(document.Lines.Sum(line => line.Quantity * line.UnitPrice), 4, MidpointRounding.AwayFromZero);
            if (amount != 0)
            {
                _context.CustomerLedgerEntries.Add(new CustomerLedgerEntry
                {
                    CompanyId = companyId,
                    CustomerId = customerId,
                    EntryType = CustomerLedgerEntryType.ReturnCredit,
                    TransactionDate = document.DocumentDate,
                    Amount = amount,
                    StockDocumentId = document.Id,
                    Note = document.DocumentNo
                });
            }
        }

        if (document.SupplierId is int supplierId
            && document.DocumentType is StockDocumentType.ManualEntry or StockDocumentType.OpeningEntry)
        {
            var payable = decimal.Round(document.Lines.Sum(line => line.Quantity * line.UnitCost), 4, MidpointRounding.AwayFromZero);
            if (payable > 0)
            {
                _context.SupplierLedgerEntries.Add(new SupplierLedgerEntry
                {
                    CompanyId = companyId,
                    SupplierId = supplierId,
                    EntryType = SupplierLedgerEntryType.PurchasePayable,
                    TransactionDate = document.DocumentDate,
                    Amount = payable,
                    StockDocumentId = document.Id,
                    DocumentNo = document.DocumentNo,
                    Note = document.Description
                });
            }
        }

        try
        {
            await _stockPosting.PostAsync(document, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DocumentPostingException ex)
        {
            throw new ValidationException([new ValidationFailure(nameof(document.Status), ex.Message)]);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ValidationException([new ValidationFailure(nameof(document.Status), "Stok başka bir işlemle değişti. Yeniden deneyin.")]);
        }
    }
}
