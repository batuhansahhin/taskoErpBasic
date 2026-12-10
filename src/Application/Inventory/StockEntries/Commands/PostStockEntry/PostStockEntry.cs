using Tasko.Application.Parties;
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
    private readonly IPartyLedgerService _ledger;
    private readonly IStockPostingService _stockPosting;

    public PostStockEntryCommandHandler(IApplicationDbContext context, IStockPostingService stockPosting, IPartyLedgerService ledger)
    {
        _ledger = ledger;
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

        if (document.DocumentType == StockDocumentType.StoreSale)
        {
            throw new ValidationException([new ValidationFailure(nameof(document.DocumentType), "Satış fişi Mağaza Satışı ekranından işlenir.")]);
        }

        if (document.Status == DocumentStatus.Posted)
        {
            throw new ValidationException([new ValidationFailure(nameof(document.Status), "Belge zaten işlendi.")]);
        }

        if (document.CustomerId is int customerId)
        {
            var credit = decimal.Round(document.Lines.Sum(line => line.Quantity * line.UnitPrice), 4, MidpointRounding.AwayFromZero);
            if (credit != 0)
            {
                _ledger.RecordCustomer(companyId, customerId, CustomerLedgerEntryType.ReturnCredit, document.DocumentDate, credit,
                    new PartyLedgerReference(StockDocumentId: document.Id, Note: document.DocumentNo));
            }
        }

        if (document.SupplierId is int supplierId
            && document.DocumentType is StockDocumentType.ManualEntry or StockDocumentType.OpeningEntry)
        {
            var payable = decimal.Round(document.Lines.Sum(line => line.Quantity * line.UnitCost), 4, MidpointRounding.AwayFromZero);
            if (payable > 0)
            {
                _ledger.RecordSupplier(companyId, supplierId, SupplierLedgerEntryType.PurchasePayable, document.DocumentDate, payable,
                    new PartyLedgerReference(document.DocumentNo, document.Id, Note: document.Description));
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
