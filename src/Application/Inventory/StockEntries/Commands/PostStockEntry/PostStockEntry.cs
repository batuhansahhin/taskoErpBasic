using ErpLite.Application.Common;
using ErpLite.Application.Common.Interfaces;
using ErpLite.Application.Common.Security;
using ErpLite.Domain.Enums;
using ErpLite.Domain.Exceptions;
using ErpLite.Domain.Inventory;
using FluentValidation.Results;
using ValidationException = ErpLite.Application.Common.Exceptions.ValidationException;

namespace ErpLite.Application.Inventory.StockEntries.Commands.PostStockEntry;

[Authorize]
public record PostStockEntryCommand(int Id) : IRequest;

public class PostStockEntryCommandHandler : IRequestHandler<PostStockEntryCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly TimeProvider _timeProvider;

    public PostStockEntryCommandHandler(IApplicationDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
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

        DocumentPosting posting;
        try
        {
            posting = document.Post(DocumentPostingRules.For(document.DocumentType), _timeProvider.GetUtcNow());
        }
        catch (DocumentPostingException ex)
        {
            throw new ValidationException([new ValidationFailure(nameof(document.Status), ex.Message)]);
        }

        _context.StockLedgerEntries.AddRange(posting.StockEntries);
        _context.CurrentAccountLedgerEntries.AddRange(posting.CurrentAccountEntries);

        await _context.SaveChangesAsync(cancellationToken);
    }
}
