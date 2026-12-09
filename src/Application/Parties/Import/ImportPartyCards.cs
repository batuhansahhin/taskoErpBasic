using System.Globalization;
using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Application.Parties.Customers.Commands.CreateCustomer;
using Tasko.Application.Parties.Suppliers.Commands.CreateSupplier;
using Tasko.Domain.Entities;
using Tasko.Domain.Enums;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;
using Columns = Tasko.Application.Common.Interfaces.PartyCardExcelColumns;

namespace Tasko.Application.Parties.Import;

/// <summary>4.12: Müşteri / tedarikçi kartlarını aktarım şablonundan toplu açar. Tek satır hatalıysa hiçbir kart yazılmaz.</summary>
[Authorize(Roles = RoleSets.PartiesWrite)]
public record ImportPartyCardsCommand(bool Suppliers, byte[] Content, bool DryRun) : IRequest<PartyCardImportDto>;

[Authorize(Roles = RoleSets.PartiesWrite)]
public record GetPartyCardTemplateQuery(bool Suppliers) : IRequest<byte[]>;

public class PartyCardImportRowDto
{
    public int RowNumber { get; init; }

    public string? Code { get; set; }

    public string Name { get; init; } = string.Empty;

    public bool IsValid => Errors.Count == 0;

    public List<string> Errors { get; init; } = [];
}

public class PartyCardImportDto
{
    public bool Imported { get; init; }

    public int ValidCount { get; init; }

    public int ErrorCount { get; init; }

    public IReadOnlyList<PartyCardImportRowDto> Rows { get; init; } = [];
}

public class GetPartyCardTemplateQueryHandler : IRequestHandler<GetPartyCardTemplateQuery, byte[]>
{
    private readonly IPartyCardWorkbook _workbook;

    public GetPartyCardTemplateQueryHandler(IPartyCardWorkbook workbook)
    {
        _workbook = workbook;
    }

    public Task<byte[]> Handle(GetPartyCardTemplateQuery request, CancellationToken cancellationToken) =>
        Task.FromResult(_workbook.CreateTemplate(request.Suppliers));
}

public class ImportPartyCardsCommandHandler : IRequestHandler<ImportPartyCardsCommand, PartyCardImportDto>
{
    private const string Yes = "Evet";
    private const string No = "Hayır";

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    private readonly IApplicationDbContext _context;
    private readonly IPartyCardWorkbook _workbook;

    public ImportPartyCardsCommandHandler(IApplicationDbContext context, IPartyCardWorkbook workbook)
    {
        _context = context;
        _workbook = workbook;
    }

    public async Task<PartyCardImportDto> Handle(ImportPartyCardsCommand request, CancellationToken cancellationToken)
    {
        IReadOnlyList<PartyCardExcelRow> parsed;
        try
        {
            parsed = _workbook.Read(request.Content);
        }
        catch (InvalidOperationException ex) when (ex.Message.StartsWith("Kolon eksik", StringComparison.Ordinal))
        {
            throw new ValidationException([new ValidationFailure("file", ex.Message)]);
        }
        catch (Exception ex) when (ex is not ValidationException)
        {
            throw new ValidationException([new ValidationFailure("file", "Excel dosyası okunamadı.")]);
        }

        if (parsed.Count == 0)
        {
            throw new ValidationException([new ValidationFailure("file", "Excel dosyasında satır yok.")]);
        }

        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var existingCodes = request.Suppliers
            ? await _context.Suppliers.Where(card => card.CompanyId == companyId).Select(card => card.Code).ToListAsync(cancellationToken)
            : await _context.Customers.Where(card => card.CompanyId == companyId).Select(card => card.Code).ToListAsync(cancellationToken);
        var takenCodes = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);
        var fileCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var rows = new List<PartyCardImportRowDto>();
        var drafts = new List<(PartyCardImportRowDto Row, PartyCardInput Input)>();
        foreach (var source in parsed)
        {
            var row = new PartyCardImportRowDto
            {
                RowNumber = source.RowNumber,
                Code = Blank(source.Get(Columns.Code)),
                Name = FirstNonBlank(source.Get(Columns.Title), source.Get(Columns.Name),
                    $"{source.Get(Columns.FirstName)} {source.Get(Columns.LastName)}".Trim())
            };
            rows.Add(row);

            if (row.Code is not null)
            {
                if (row.Code.Length > 16)
                {
                    row.Errors.Add("Kod en fazla 16 karakter olabilir.");
                }
                else if (takenCodes.Contains(row.Code))
                {
                    row.Errors.Add($"{row.Code} kodu kullanılıyor.");
                }
                else if (!fileCodes.Add(row.Code))
                {
                    row.Errors.Add($"{row.Code} kodu dosyada birden fazla kez geçiyor.");
                }
            }

            var input = BuildInput(source, request.Suppliers, row.Errors);
            if (input is null)
            {
                continue;
            }

            var validation = request.Suppliers
                ? await new CreateSupplierCommandValidator().ValidateAsync((CreateSupplierCommand)input, cancellationToken)
                : await new CreateCustomerCommandValidator().ValidateAsync((CreateCustomerCommand)input, cancellationToken);
            row.Errors.AddRange(validation.Errors.Select(error => error.ErrorMessage).Distinct());
            if (row.IsValid)
            {
                drafts.Add((row, input));
            }
        }

        var errorCount = rows.Count(row => !row.IsValid);
        if (request.DryRun || errorCount > 0)
        {
            return new PartyCardImportDto { Imported = false, ValidCount = rows.Count - errorCount, ErrorCount = errorCount, Rows = rows };
        }

        await _context.ExecuteInTransactionAsync(async token =>
        {
            foreach (var (row, input) in drafts)
            {
                PartyCard card = request.Suppliers ? new Supplier { CompanyId = companyId } : new Customer { CompanyId = companyId };
                card.Code = row.Code ?? await NextFreeCodeAsync(companyId, request.Suppliers, takenCodes, fileCodes, token);
                await PartyCardMapper.ApplyAsync(
                    _context,
                    companyId,
                    card,
                    input,
                    request.Suppliers ? Supplier.DefaultAccountCategory : Customer.DefaultAccountCategory,
                    token);
                if (card is Supplier supplier)
                {
                    _context.Suppliers.Add(supplier);
                }
                else
                {
                    _context.Customers.Add((Customer)card);
                }

                await _context.SaveChangesAsync(token);
                row.Code = card.Code;
            }
        }, cancellationToken);

        return new PartyCardImportDto { Imported = true, ValidCount = rows.Count, ErrorCount = 0, Rows = rows };
    }

    private async Task<string> NextFreeCodeAsync(
        int companyId,
        bool suppliers,
        HashSet<string> taken,
        HashSet<string> fileCodes,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            var code = await PartyNumbers.NextAsync(_context, companyId, suppliers ? "Supplier" : "Customer", cancellationToken);
            if (!taken.Contains(code) && !fileCodes.Contains(code))
            {
                taken.Add(code);
                return code;
            }
        }
    }

    /// <summary>Şablon değerlerini kart girişine çevirir; kapalı liste dışı değerler satır hatasıdır.</summary>
    private static PartyCardInput? BuildInput(PartyCardExcelRow source, bool suppliers, List<string> errors)
    {
        var currency = source.Get(Columns.Currency);
        if (currency.Length > 0 && !string.Equals(currency, "TRY", StringComparison.OrdinalIgnoreCase))
        {
            errors.Add($"Para birimi yalnız TRY olabilir ({currency}).");
        }

        PartyKind? kind = Same(source.Get(Columns.Kind), "Şirket") ? PartyKind.Company
            : Same(source.Get(Columns.Kind), "Kişi") ? PartyKind.Person
            : null;
        if (kind is null)
        {
            errors.Add($"Müşteri tipi Şirket ya da Kişi olmalı ({Shown(source.Get(Columns.Kind))}).");
        }

        var online = YesNo(source, Columns.OnlineReconciliation, false, errors);
        var usedOnInvoice = YesNo(source, Columns.UsedOnInvoice, true, errors);
        var eInvoice = YesNo(source, Columns.EInvoice, false, errors);
        var eDespatch = YesNo(source, Columns.EDespatch, false, errors);

        var addresses = new List<PartyAddressDto>();
        var addressType = source.Get(Columns.AddressType);
        var hasAddress = new[] { Columns.City, Columns.District, Columns.Neighbourhood, Columns.Street, Columns.BuildingNo, Columns.DoorNo, Columns.FreeText, Columns.PostalCode }
            .Any(key => source.Get(key).Length > 0);
        if (addressType.Length > 0 && !Same(addressType, "Fatura Adresi"))
        {
            errors.Add($"Adres tipi yalnız Fatura Adresi olabilir ({addressType}).");
        }
        else if (hasAddress)
        {
            addresses.Add(new PartyAddressDto
            {
                AddressType = PartyAddressType.Invoice,
                IsPrimary = true,
                Country = Blank(source.Get(Columns.Country)),
                City = Blank(source.Get(Columns.City)),
                District = Blank(source.Get(Columns.District)),
                Neighbourhood = Blank(source.Get(Columns.Neighbourhood)),
                Street = Blank(source.Get(Columns.Street)),
                BuildingNo = Blank(source.Get(Columns.BuildingNo)),
                DoorNo = Blank(source.Get(Columns.DoorNo)),
                FreeText = Blank(source.Get(Columns.FreeText)),
                PostalCode = Blank(source.Get(Columns.PostalCode))
            });
        }

        var contacts = new List<PartyContactDto>();
        var contactType = source.Get(Columns.ContactType);
        var contactValue = source.Get(Columns.ContactValue);
        if (contactType.Length > 0 || contactValue.Length > 0)
        {
            PartyContactType? type = Same(contactType, "Cep Telefonu") ? PartyContactType.Mobile
                : Same(contactType, "Telefon") ? PartyContactType.Phone
                : Same(contactType, "E-posta") ? PartyContactType.Email
                : null;
            if (type is null)
            {
                errors.Add($"İletişim tipi Cep Telefonu, Telefon ya da E-posta olmalı ({Shown(contactType)}).");
            }
            else
            {
                contacts.Add(new PartyContactDto { ContactType = type.Value, Value = contactValue });
            }
        }

        var termDays = 0;
        var termText = source.Get(Columns.PaymentTermDays);
        if (termText.Length > 0 && !int.TryParse(termText, NumberStyles.Integer, CultureInfo.InvariantCulture, out termDays))
        {
            errors.Add($"Vade gün tam sayı olmalı ({termText}).");
        }

        if (errors.Count > 0 || kind is null)
        {
            return null;
        }

        var person = kind == PartyKind.Person;
        var contactPerson = source.Get(Columns.ContactPerson);
        var taxOffice = source.Get(Columns.TaxOffice).Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        var name = source.Get(Columns.Name);
        var title = source.Get(Columns.Title);
        var common = new
        {
            Name = person ? name : FirstNonBlank(title, name),
            AccountCategory = Blank(source.Get(Columns.Category)),
            Title = person ? null : FirstNonBlank(title, name),
            FirstName = person ? Blank(source.Get(Columns.FirstName)) : null,
            LastName = person ? Blank(source.Get(Columns.LastName)) : null,
            TaxNumber = Blank(person ? source.Get(Columns.Tckn) : source.Get(Columns.Vkn)),
            ContactPersons = contactPerson.Length > 0 ? new[] { new PartyContactPersonDto { FullName = contactPerson } } : []
        };

        return suppliers
            ? new CreateSupplierCommand
            {
                PartyKind = kind.Value,
                Name = common.Name,
                AccountCategory = common.AccountCategory,
                Title = common.Title,
                FirstName = common.FirstName,
                LastName = common.LastName,
                TaxOffice = taxOffice,
                TaxNumber = common.TaxNumber,
                OnlineReconciliation = online,
                UsedOnInvoice = usedOnInvoice,
                IsEInvoiceTaxpayer = eInvoice,
                IsEDespatchTaxpayer = eDespatch,
                PaymentTermDays = termDays,
                Addresses = addresses,
                Contacts = contacts,
                ContactPersons = common.ContactPersons
            }
            : new CreateCustomerCommand
            {
                PartyKind = kind.Value,
                Name = common.Name,
                AccountCategory = common.AccountCategory,
                Title = common.Title,
                FirstName = common.FirstName,
                LastName = common.LastName,
                TaxOffice = taxOffice,
                TaxNumber = common.TaxNumber,
                OnlineReconciliation = online,
                UsedOnInvoice = usedOnInvoice,
                IsEInvoiceTaxpayer = eInvoice,
                IsEDespatchTaxpayer = eDespatch,
                PaymentTermDays = termDays,
                Addresses = addresses,
                Contacts = contacts,
                ContactPersons = common.ContactPersons
            };
    }

    private static bool YesNo(PartyCardExcelRow source, string column, bool fallback, List<string> errors)
    {
        var value = source.Get(column);
        if (value.Length == 0)
        {
            return fallback;
        }

        if (Same(value, Yes))
        {
            return true;
        }

        if (Same(value, No))
        {
            return false;
        }

        errors.Add($"{column} Evet ya da Hayır olmalı ({value}).");
        return fallback;
    }

    private static bool Same(string value, string expected) =>
        string.Compare(value.Trim(), expected, Turkish, CompareOptions.IgnoreCase) == 0;

    private static string? Blank(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Shown(string value) => value.Length == 0 ? "boş" : value;

    private static string FirstNonBlank(params string[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim() ?? string.Empty;
}
