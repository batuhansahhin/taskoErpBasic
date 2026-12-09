using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Numbering;
using Tasko.Application.Numbering.Queries.GetCompanyProfile;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Numbering.Commands.UpdateCompanyProfile;

[Authorize(Roles = RoleSets.Admin)]
public record UpdateCompanySeriesInput
{
    public string Key { get; init; } = string.Empty;

    public string Prefix { get; init; } = string.Empty;

    public int Digits { get; init; }
}

[Authorize(Roles = RoleSets.Admin)]
public record UpdateCompanyProfileCommand : IRequest<CompanyProfileDto>
{
    public string Name { get; init; } = string.Empty;

    public string? TaxNumber { get; init; }

    public int QuantityPrecision { get; init; }

    public int PricePrecision { get; init; }

    public bool PricesExcludeVat { get; init; }

    public List<UpdateCompanySeriesInput> Series { get; init; } = [];
}

public class UpdateCompanyProfileCommandValidator : AbstractValidator<UpdateCompanyProfileCommand>
{
    public UpdateCompanyProfileCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(200).WithMessage("Şirket adı zorunludur.");
        RuleFor(command => command.TaxNumber).MaximumLength(11);
        RuleFor(command => command.QuantityPrecision).InclusiveBetween(0, 5).WithMessage("Miktar hassasiyeti 0 ile 5 arasında olmalı.");
        RuleFor(command => command.PricePrecision).InclusiveBetween(0, 5).WithMessage("Birim fiyat hassasiyeti 0 ile 5 arasında olmalı.");
        RuleForEach(command => command.Series).ChildRules(series =>
        {
            series.RuleFor(item => item.Prefix).MaximumLength(6).Matches("^[A-Za-z0-9.]*$").WithMessage("Önek yalnız harf, rakam ve nokta içerebilir.");
            series.RuleFor(item => item.Digits).InclusiveBetween(1, 10).WithMessage("Hane 1 ile 10 arasında olmalı.");
        });
    }
}

public class UpdateCompanyProfileCommandHandler : IRequestHandler<UpdateCompanyProfileCommand, CompanyProfileDto>
{
    private readonly IApplicationDbContext _context;
    private readonly ISender _sender;

    public UpdateCompanyProfileCommandHandler(IApplicationDbContext context, ISender sender)
    {
        _context = context;
        _sender = sender;
    }

    public async Task<CompanyProfileDto> Handle(UpdateCompanyProfileCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        await NumberSeriesBook.EnsureAsync(_context, companyId, cancellationToken);
        var company = await _context.Companies.SingleAsync(item => item.Id == companyId, cancellationToken);
        company.Name = request.Name.Trim();
        company.TaxNumber = string.IsNullOrWhiteSpace(request.TaxNumber) ? null : request.TaxNumber.Trim();
        company.QuantityPrecision = request.QuantityPrecision;
        company.PricePrecision = request.PricePrecision;
        company.PricesExcludeVat = request.PricesExcludeVat;

        var series = await _context.NumberSeries.Where(item => item.CompanyId == companyId).ToListAsync(cancellationToken);
        foreach (var input in request.Series)
        {
            var row = series.SingleOrDefault(item => item.Key == input.Key);
            if (row is null)
            {
                throw new ValidationException([new ValidationFailure(nameof(request.Series), "Numara kalıbı bulunamadı.")]);
            }

            row.Prefix = input.Prefix.Trim().ToUpperInvariant();
            row.Digits = input.Digits;
        }

        await _context.SaveChangesAsync(cancellationToken);
        return await _sender.Send(new GetCompanyProfileQuery(), cancellationToken);
    }
}
