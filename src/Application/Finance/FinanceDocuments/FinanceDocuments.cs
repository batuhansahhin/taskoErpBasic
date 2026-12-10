using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Numbering;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using Tasko.Domain.Exceptions;
using Tasko.Domain.Finance;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Finance.FinanceDocuments;

public class FinanceDocumentListItemDto
{
    public int Id { get; init; }

    public FinanceDocumentType DocumentType { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    public DateOnly DocumentDate { get; init; }

    public string? Description { get; init; }

    public DocumentStatus Status { get; init; }

    /// <summary>Başlık kasası veya bankası (tahsilat, tediye, havale).</summary>
    public string? HeaderAccountName { get; init; }

    public int LineCount { get; init; }

    public decimal TotalDebit { get; init; }

    public decimal TotalCredit { get; init; }
}

public class FinanceDocumentLineDto
{
    public FinanceAccountKind AccountKind { get; init; }

    public int AccountId { get; init; }

    public string AccountCode { get; init; } = string.Empty;

    public string AccountName { get; init; } = string.Empty;

    public bool IsHeader { get; init; }

    public decimal Debit { get; init; }

    public decimal Credit { get; init; }

    public decimal? VatRate { get; init; }

    public decimal? VatAmount { get; init; }

    public string? Note { get; init; }
}

public class FinanceDocumentDetailDto
{
    public int Id { get; init; }

    public FinanceDocumentType DocumentType { get; init; }

    public string DocumentNo { get; init; } = string.Empty;

    public DateOnly DocumentDate { get; init; }

    public string? Description { get; init; }

    public DocumentStatus Status { get; init; }

    public IReadOnlyList<FinanceDocumentLineDto> Lines { get; init; } = [];
}

[Authorize(Roles = RoleSets.Finance)]
public record GetFinanceDocumentsQuery(FinanceDocumentType? DocumentType = null) : IRequest<IReadOnlyList<FinanceDocumentListItemDto>>;

public class GetFinanceDocumentsQueryHandler : IRequestHandler<GetFinanceDocumentsQuery, IReadOnlyList<FinanceDocumentListItemDto>>
{
    private readonly IApplicationDbContext _context;

    public GetFinanceDocumentsQueryHandler(IApplicationDbContext context) => _context = context;

    public async Task<IReadOnlyList<FinanceDocumentListItemDto>> Handle(GetFinanceDocumentsQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var query = _context.FinanceDocuments.AsNoTracking().Where(d => d.CompanyId == companyId);
        if (request.DocumentType is FinanceDocumentType type)
        {
            query = query.Where(d => d.DocumentType == type);
        }

        return await query
            .OrderByDescending(d => d.DocumentDate)
            .ThenByDescending(d => d.Id)
            .Select(d => new FinanceDocumentListItemDto
            {
                Id = d.Id,
                DocumentType = d.DocumentType,
                DocumentNo = d.DocumentNo,
                DocumentDate = d.DocumentDate,
                Description = d.Description,
                Status = d.Status,
                HeaderAccountName = d.Lines
                    .Where(l => l.IsHeader)
                    .Select(l => l.CashAccount != null ? l.CashAccount.Name : l.BankAccount != null ? l.BankAccount.Name : null)
                    .FirstOrDefault(),
                LineCount = d.Lines.Count,
                TotalDebit = d.Lines.Sum(l => (decimal?)l.Debit) ?? 0,
                TotalCredit = d.Lines.Sum(l => (decimal?)l.Credit) ?? 0
            })
            .ToListAsync(cancellationToken);
    }
}

[Authorize(Roles = RoleSets.Finance)]
public record GetFinanceDocumentQuery(int Id) : IRequest<FinanceDocumentDetailDto>;

public class GetFinanceDocumentQueryHandler : IRequestHandler<GetFinanceDocumentQuery, FinanceDocumentDetailDto>
{
    private readonly IApplicationDbContext _context;

    public GetFinanceDocumentQueryHandler(IApplicationDbContext context) => _context = context;

    public async Task<FinanceDocumentDetailDto> Handle(GetFinanceDocumentQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var document = await _context.FinanceDocuments
            .AsNoTracking()
            .Where(d => d.CompanyId == companyId && d.Id == request.Id)
            .Select(d => new FinanceDocumentDetailDto
            {
                Id = d.Id,
                DocumentType = d.DocumentType,
                DocumentNo = d.DocumentNo,
                DocumentDate = d.DocumentDate,
                Description = d.Description,
                Status = d.Status,
                Lines = d.Lines
                    .OrderByDescending(l => l.IsHeader)
                    .ThenBy(l => l.Id)
                    .Select(l => new FinanceDocumentLineDto
                    {
                        AccountKind = l.AccountKind,
                        AccountId = l.CustomerId ?? l.SupplierId ?? l.CashAccountId ?? l.BankAccountId ?? l.ExpenseCardId ?? 0,
                        AccountCode = l.Customer != null ? l.Customer.Code
                            : l.Supplier != null ? l.Supplier.Code
                            : l.CashAccount != null ? l.CashAccount.Code
                            : l.BankAccount != null ? l.BankAccount.Code
                            : l.ExpenseCard != null ? l.ExpenseCard.Code : string.Empty,
                        AccountName = l.Customer != null ? l.Customer.Name
                            : l.Supplier != null ? l.Supplier.Name
                            : l.CashAccount != null ? l.CashAccount.Name
                            : l.BankAccount != null ? l.BankAccount.Name
                            : l.ExpenseCard != null ? l.ExpenseCard.Name : string.Empty,
                        IsHeader = l.IsHeader,
                        Debit = l.Debit,
                        Credit = l.Credit,
                        VatRate = l.VatRate,
                        VatAmount = l.VatAmount,
                        Note = l.Note
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        Guard.Against.NotFound(request.Id, document);
        return document!;
    }
}

/// <summary>Taslak finans fişi. Tip kuralı ve denklik taslakta da uygulanır; deftere yalnız <see cref="PostFinanceDocumentCommand"/> yazar.</summary>
[Authorize(Roles = RoleSets.Finance)]
public record SaveFinanceDocumentCommand : IRequest<int>
{
    /// <summary>Boşsa yeni fiş; doluysa taslak değiştirilir.</summary>
    public int? Id { get; init; }

    public FinanceDocumentType DocumentType { get; init; }

    public DateOnly DocumentDate { get; init; }

    public string? Description { get; init; }

    public IReadOnlyList<FinanceDocumentLineInput> Lines { get; init; } = [];
}

public class SaveFinanceDocumentCommandValidator : AbstractValidator<SaveFinanceDocumentCommand>
{
    public SaveFinanceDocumentCommandValidator()
    {
        RuleFor(v => v.DocumentType).Must(FinancePostingRules.IsDefined).WithMessage("Fiş tipi için işleme kuralı yok.");
        RuleFor(v => v.DocumentDate).NotEmpty().WithMessage("Fiş tarihi zorunlu.");
        RuleFor(v => v.Description).MaximumLength(500);
        RuleFor(v => v.Lines).NotEmpty().WithMessage("Fişte en az bir satır olmalı.")
            .Must(lines => lines.Count <= 200).WithMessage("Fişte en fazla 200 satır olabilir.");
        RuleForEach(v => v.Lines).SetValidator(new FinanceDocumentLineInputValidator());
    }
}

public class SaveFinanceDocumentCommandHandler : IRequestHandler<SaveFinanceDocumentCommand, int>
{
    private readonly IApplicationDbContext _context;

    public SaveFinanceDocumentCommandHandler(IApplicationDbContext context) => _context = context;

    public async Task<int> Handle(SaveFinanceDocumentCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        FinanceDocument document;
        if (request.Id is int id)
        {
            var existing = await _context.FinanceDocuments
                .Include(d => d.Lines)
                .SingleOrDefaultAsync(d => d.Id == id && d.CompanyId == companyId, cancellationToken);
            Guard.Against.NotFound(id, existing);
            if (existing.Status == DocumentStatus.Posted)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.Id), "İşlenmiş fiş değiştirilemez.")]);
            }

            if (existing.DocumentType != request.DocumentType)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.DocumentType), "Fiş tipi değiştirilemez.")]);
            }

            document = existing;
            document.DocumentDate = request.DocumentDate;
            document.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        }
        else
        {
            var number = await NumberSeriesBook.NextAsync(
                _context, companyId, FinancePostingRules.NumberSeriesKey(request.DocumentType), cancellationToken);
            document = FinanceDocument.CreateDraft(companyId, request.DocumentType, number, request.DocumentDate, request.Description);
            _context.FinanceDocuments.Add(document);
        }

        await FinanceDocumentBuilder.FillAsync(_context, companyId, document, request.Lines, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return document.Id;
    }
}

/// <summary>Taslağı işler: cari satırları deftere yazılır, kasa/banka bakiyesi fiş satırlarından oluşur. İşlenmiş fiş değiştirilemez.</summary>
[Authorize(Roles = RoleSets.Finance)]
public record PostFinanceDocumentCommand(int Id) : IRequest;

public class PostFinanceDocumentCommandHandler : IRequestHandler<PostFinanceDocumentCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly IFinancePostingService _posting;

    public PostFinanceDocumentCommandHandler(IApplicationDbContext context, IFinancePostingService posting)
    {
        _context = context;
        _posting = posting;
    }

    public async Task Handle(PostFinanceDocumentCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var document = await _context.FinanceDocuments
            .Include(d => d.Lines)
            .SingleOrDefaultAsync(d => d.Id == request.Id && d.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.Id, document);

        try
        {
            _posting.Post(document);
        }
        catch (DocumentPostingException ex)
        {
            throw new ValidationException([new ValidationFailure(nameof(document.Status), ex.Message)]);
        }

        await _context.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Yalnız taslak fiş silinir.</summary>
[Authorize(Roles = RoleSets.Finance)]
public record DeleteFinanceDocumentCommand(int Id) : IRequest;

public class DeleteFinanceDocumentCommandHandler : IRequestHandler<DeleteFinanceDocumentCommand>
{
    private readonly IApplicationDbContext _context;

    public DeleteFinanceDocumentCommandHandler(IApplicationDbContext context) => _context = context;

    public async Task Handle(DeleteFinanceDocumentCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var document = await _context.FinanceDocuments
            .Include(d => d.Lines)
            .SingleOrDefaultAsync(d => d.Id == request.Id && d.CompanyId == companyId, cancellationToken);
        Guard.Against.NotFound(request.Id, document);
        if (document.Status == DocumentStatus.Posted)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Id), "İşlenmiş fiş silinemez.")]);
        }

        _context.FinanceDocuments.Remove(document);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
