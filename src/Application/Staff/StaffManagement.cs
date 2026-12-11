using System.Security.Cryptography;
using FluentValidation.Results;
using Tasko.Application.Common.Exceptions;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Constants;
using Tasko.Domain.Entities;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Staff;

public class StaffMemberDto
{
    /// <summary>Kimlik hesabı kimliği.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Profil numarası (ekranda ID); profili olmayan eski hesapta yoktur.</summary>
    public int? ProfileId { get; init; }

    public string Email { get; init; } = string.Empty;

    public string FirstName { get; init; } = string.Empty;

    public string LastName { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public string? Title { get; init; }

    public string? Address { get; init; }

    public string? BloodType { get; init; }

    public string? EmergencyContactName { get; init; }

    public string? EmergencyContactPhone { get; init; }

    public DateOnly? StartDate { get; init; }

    public DateOnly? EndDate { get; init; }

    public IReadOnlyList<string> Roles { get; init; } = [];

    public bool IsActive { get; init; }

    public bool IsSelf { get; init; }

    public DateTimeOffset? CreatedAt { get; init; }

    public DateTimeOffset? UpdatedAt { get; init; }
}

public class CreatedStaffDto
{
    public StaffMemberDto Member { get; init; } = new();

    /// <summary>Tek kullanımlık ilk giriş kodu; yalnız bu yanıtta döner, bir daha okunamaz.</summary>
    public string TemporaryPassword { get; init; } = string.Empty;
}

internal static class StaffRules
{
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";

    public static ValidationException Fail(string field, string message) => new([new ValidationFailure(field, message)]);

    public static string? Digits(string? phone)
    {
        var digits = new string((phone ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
        return digits.Length == 0 ? null : digits;
    }

    public static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>XXXX-XXXX: büyük harf, küçük harf ve rakam içerir; karışan O/0/I/l/1 kullanılmaz.</summary>
    public static string NewFirstLoginCode()
    {
        while (true)
        {
            var chars = Enumerable.Range(0, 8).Select(_ => CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)]).ToArray();
            if (chars.Any(char.IsUpper) && chars.Any(char.IsLower) && chars.Any(char.IsDigit))
            {
                return $"{new string(chars, 0, 4)}-{new string(chars, 4, 4)}";
            }
        }
    }

    /// <summary>Son aktif Yönetici pasife alınamaz, silinemez, Yönetici rolü kaldırılamaz.</summary>
    public static async Task EnsureAdministratorRemainsAsync(IStaffAccountService accounts, string userId, bool staysActiveAdministrator)
    {
        if (staysActiveAdministrator)
        {
            return;
        }

        var admins = await accounts.ActiveAdministratorIdsAsync();
        if (admins.Count == 1 && admins[0] == userId)
        {
            throw Fail("Roles", "Son aktif Yönetici'nin yetkisi kaldırılamaz, pasife alınamaz veya silinemez.");
        }
    }

    public static StaffMemberDto Map(StaffAccount account, StaffProfile? profile, string? currentUserId) => new()
    {
        Id = account.Id,
        ProfileId = profile?.Id,
        Email = account.Email,
        FirstName = profile?.FirstName ?? string.Empty,
        LastName = profile?.LastName ?? string.Empty,
        Phone = profile?.Phone,
        Title = profile?.Title,
        Address = profile?.Address,
        BloodType = profile?.BloodType,
        EmergencyContactName = profile?.EmergencyContactName,
        EmergencyContactPhone = profile?.EmergencyContactPhone,
        StartDate = profile?.StartDate,
        EndDate = profile?.EndDate,
        Roles = account.Roles,
        IsActive = (profile?.IsActive ?? true) && !account.IsLocked,
        IsSelf = account.Id == currentUserId,
        CreatedAt = profile?.Created,
        UpdatedAt = profile?.LastModified
    };
}

/// <summary>Personel listesi (silinenler hariç), profil numarasına, yoksa e-postaya göre sıralı.</summary>
[Authorize(Roles = RoleSets.Admin)]
public record ListStaffQuery : IRequest<IReadOnlyList<StaffMemberDto>>;

public class ListStaffQueryHandler : IRequestHandler<ListStaffQuery, IReadOnlyList<StaffMemberDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IStaffAccountService _accounts;
    private readonly IUser _user;

    public ListStaffQueryHandler(IApplicationDbContext context, IStaffAccountService accounts, IUser user)
    {
        _context = context;
        _accounts = accounts;
        _user = user;
    }

    public async Task<IReadOnlyList<StaffMemberDto>> Handle(ListStaffQuery request, CancellationToken cancellationToken)
    {
        var accounts = await _accounts.ListAsync(cancellationToken);
        var profiles = await _context.StaffProfiles.AsNoTracking().ToDictionaryAsync(profile => profile.UserId, cancellationToken);
        return accounts
            .Where(account => !(profiles.TryGetValue(account.Id, out var profile) && profile.IsDeleted))
            .Select(account => StaffRules.Map(account, profiles.GetValueOrDefault(account.Id), _user.Id))
            .OrderBy(member => member.ProfileId ?? int.MaxValue)
            .ThenBy(member => member.Email, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}

/// <summary>Ekle ve düzenle formunun ortak alanları.</summary>
public abstract record StaffInput
{
    public string FirstName { get; init; } = string.Empty;

    public string LastName { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string? Phone { get; init; }

    public string? Title { get; init; }

    public string? Address { get; init; }

    public string? BloodType { get; init; }

    public string? EmergencyContactName { get; init; }

    public string? EmergencyContactPhone { get; init; }

    public DateOnly? StartDate { get; init; }

    public List<string> Roles { get; init; } = [];

    internal void ApplyTo(StaffProfile profile)
    {
        profile.FirstName = FirstName.Trim();
        profile.LastName = LastName.Trim();
        profile.Phone = StaffRules.Digits(Phone);
        profile.Title = StaffRules.Clean(Title);
        profile.Address = StaffRules.Clean(Address);
        profile.BloodType = StaffRules.Clean(BloodType);
        profile.EmergencyContactName = StaffRules.Clean(EmergencyContactName);
        profile.EmergencyContactPhone = StaffRules.Digits(EmergencyContactPhone);
        profile.StartDate = StartDate;
    }
}

public abstract class StaffInputValidator<T> : AbstractValidator<T> where T : StaffInput
{
    protected StaffInputValidator()
    {
        RuleFor(input => input.FirstName).NotEmpty().WithMessage("Ad zorunludur.").MaximumLength(StaffProfile.NameMaxLength);
        RuleFor(input => input.LastName).NotEmpty().WithMessage("Soyad zorunludur.").MaximumLength(StaffProfile.NameMaxLength);
        RuleFor(input => input.Email).NotEmpty().WithMessage("E-posta zorunludur.").EmailAddress().WithMessage("Geçerli bir e-posta girin.").MaximumLength(256);
        RuleFor(input => StaffRules.Digits(input.Phone)).MaximumLength(StaffProfile.PhoneMaxLength).OverridePropertyName("Phone");
        RuleFor(input => StaffRules.Digits(input.EmergencyContactPhone)).MaximumLength(StaffProfile.PhoneMaxLength).OverridePropertyName("EmergencyContactPhone");
        RuleFor(input => input.Title).MaximumLength(StaffProfile.TitleMaxLength);
        RuleFor(input => input.Address).MaximumLength(StaffProfile.AddressMaxLength);
        RuleFor(input => input.EmergencyContactName).MaximumLength(StaffProfile.ContactNameMaxLength);
        RuleFor(input => input.BloodType).Must(value => string.IsNullOrWhiteSpace(value) || BloodTypes.All.Contains(value.Trim()))
            .WithMessage("Geçersiz kan grubu.");
        RuleFor(input => input.Roles).NotEmpty().WithMessage("En az bir rol seçin.")
            .Must(roles => roles.All(Roles.All.Contains)).WithMessage("Geçersiz rol.");
    }
}

[Authorize(Roles = RoleSets.Admin)]
public record CreateStaffCommand : StaffInput, IRequest<CreatedStaffDto>;

public class CreateStaffCommandValidator : StaffInputValidator<CreateStaffCommand>;

public class CreateStaffCommandHandler : IRequestHandler<CreateStaffCommand, CreatedStaffDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IStaffAccountService _accounts;
    private readonly IUser _user;

    public CreateStaffCommandHandler(IApplicationDbContext context, IStaffAccountService accounts, IUser user)
    {
        _context = context;
        _accounts = accounts;
        _user = user;
    }

    public async Task<CreatedStaffDto> Handle(CreateStaffCommand request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim();
        if (await _accounts.FindIdByEmailAsync(email) is not null)
        {
            throw new ConflictException("Bu e-posta ile kayıtlı personel var.");
        }

        var code = StaffRules.NewFirstLoginCode();
        var roles = request.Roles.Distinct(StringComparer.Ordinal).ToList();
        var (userId, error) = await _accounts.CreateAsync(email, code, roles);
        if (userId is null)
        {
            throw StaffRules.Fail("Email", error ?? "Personel hesabı açılamadı.");
        }

        var profile = new StaffProfile { UserId = userId };
        request.ApplyTo(profile);
        _context.StaffProfiles.Add(profile);
        await _context.SaveChangesAsync(cancellationToken);

        var account = await _accounts.FindAsync(userId) ?? new StaffAccount(userId, email, roles, false);
        return new CreatedStaffDto { Member = StaffRules.Map(account, profile, _user.Id), TemporaryPassword = code };
    }
}

[Authorize(Roles = RoleSets.Admin)]
public record UpdateStaffCommand : StaffInput, IRequest<StaffMemberDto>
{
    public string Id { get; init; } = string.Empty;

    public bool IsActive { get; init; } = true;

    public DateOnly? EndDate { get; init; }
}

public class UpdateStaffCommandValidator : StaffInputValidator<UpdateStaffCommand>
{
    public UpdateStaffCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
        RuleFor(command => command).Must(command => command.EndDate is null || command.StartDate is null || command.EndDate >= command.StartDate)
            .WithMessage("İşten çıkış tarihi işe girişten önce olamaz.").OverridePropertyName("EndDate");
    }
}

public class UpdateStaffCommandHandler : IRequestHandler<UpdateStaffCommand, StaffMemberDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IStaffAccountService _accounts;
    private readonly IUser _user;

    public UpdateStaffCommandHandler(IApplicationDbContext context, IStaffAccountService accounts, IUser user)
    {
        _context = context;
        _accounts = accounts;
        _user = user;
    }

    public async Task<StaffMemberDto> Handle(UpdateStaffCommand request, CancellationToken cancellationToken)
    {
        var account = await _accounts.FindAsync(request.Id);
        var profile = await _context.StaffProfiles.FirstOrDefaultAsync(row => row.UserId == request.Id, cancellationToken);
        if (account is null || profile?.IsDeleted == true)
        {
            throw new NotFoundException(request.Id, "Personel");
        }

        var roles = request.Roles.Distinct(StringComparer.Ordinal).ToList();
        if (request.Id == _user.Id && !request.IsActive)
        {
            throw StaffRules.Fail("IsActive", "Kendi hesabınızı pasife alamazsınız.");
        }

        await StaffRules.EnsureAdministratorRemainsAsync(_accounts, request.Id, request.IsActive && roles.Contains(Roles.Administrator));

        var email = request.Email.Trim();
        if (!string.Equals(email, account.Email, StringComparison.OrdinalIgnoreCase))
        {
            if (await _accounts.FindIdByEmailAsync(email) is { } owner && owner != request.Id)
            {
                throw new ConflictException("Bu e-posta ile kayıtlı personel var.");
            }

            if (await _accounts.SetEmailAsync(request.Id, email) is { } emailError)
            {
                throw StaffRules.Fail("Email", emailError);
            }
        }

        await _accounts.SetRolesAsync(request.Id, roles);
        if (request.IsActive == account.IsLocked)
        {
            await _accounts.SetLockedAsync(request.Id, !request.IsActive);
        }

        if (profile is null)
        {
            profile = new StaffProfile { UserId = request.Id };
            _context.StaffProfiles.Add(profile);
        }

        request.ApplyTo(profile);
        profile.EndDate = request.EndDate;
        profile.IsActive = request.IsActive;
        await _context.SaveChangesAsync(cancellationToken);

        var updated = await _accounts.FindAsync(request.Id) ?? account;
        return StaffRules.Map(updated, profile, _user.Id);
    }
}

[Authorize(Roles = RoleSets.Admin)]
public record SetStaffPasswordCommand(string Id, string Password) : IRequest;

public class SetStaffPasswordCommandValidator : AbstractValidator<SetStaffPasswordCommand>
{
    public SetStaffPasswordCommandValidator()
    {
        RuleFor(command => command.Password).NotEmpty().MinimumLength(8).WithMessage("Şifre en az 8 karakter olmalı.");
    }
}

public class SetStaffPasswordCommandHandler : IRequestHandler<SetStaffPasswordCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly IStaffAccountService _accounts;
    private readonly IUser _user;

    public SetStaffPasswordCommandHandler(IApplicationDbContext context, IStaffAccountService accounts, IUser user)
    {
        _context = context;
        _accounts = accounts;
        _user = user;
    }

    public async Task Handle(SetStaffPasswordCommand request, CancellationToken cancellationToken)
    {
        if (request.Id == _user.Id)
        {
            throw StaffRules.Fail("Password", "Kendi şifrenizi şifre değiştirme ekranından değiştirin.");
        }

        if (await _accounts.FindAsync(request.Id) is null
            || await _context.StaffProfiles.AnyAsync(profile => profile.UserId == request.Id && profile.IsDeleted, cancellationToken))
        {
            throw new NotFoundException(request.Id, "Personel");
        }

        if (await _accounts.ResetPasswordAsync(request.Id, request.Password) is { } error)
        {
            throw StaffRules.Fail("Password", error);
        }
    }
}

/// <summary>Personeli siler: hesap kalıcı kilitlenir, profil gizlenir; işlem geçmişinde adı kalır.</summary>
[Authorize(Roles = RoleSets.Admin)]
public record DeleteStaffCommand(string Id) : IRequest;

public class DeleteStaffCommandHandler : IRequestHandler<DeleteStaffCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly IStaffAccountService _accounts;
    private readonly IUser _user;

    public DeleteStaffCommandHandler(IApplicationDbContext context, IStaffAccountService accounts, IUser user)
    {
        _context = context;
        _accounts = accounts;
        _user = user;
    }

    public async Task Handle(DeleteStaffCommand request, CancellationToken cancellationToken)
    {
        if (request.Id == _user.Id)
        {
            throw StaffRules.Fail("Id", "Kendi hesabınızı silemezsiniz.");
        }

        var account = await _accounts.FindAsync(request.Id);
        var profile = await _context.StaffProfiles.FirstOrDefaultAsync(row => row.UserId == request.Id, cancellationToken);
        if (account is null || profile?.IsDeleted == true)
        {
            throw new NotFoundException(request.Id, "Personel");
        }

        await StaffRules.EnsureAdministratorRemainsAsync(_accounts, request.Id, false);
        await _accounts.SetLockedAsync(request.Id, true);
        if (profile is null)
        {
            profile = new StaffProfile { UserId = request.Id, FirstName = account.Email, LastName = string.Empty };
            _context.StaffProfiles.Add(profile);
        }

        profile.IsActive = false;
        profile.IsDeleted = true;
        await _context.SaveChangesAsync(cancellationToken);
    }
}
