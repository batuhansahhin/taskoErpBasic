using Tasko.Application.Common;
using Tasko.Application.Common.Interfaces;
using Tasko.Application.Common.Security;
using Tasko.Domain.Entities;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Inventory.Warehouses;

public class WarehouseDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;
}

[Authorize(Roles = RoleSets.InventoryRead)]
public record GetWarehousesQuery : IRequest<IReadOnlyList<WarehouseDto>>;

public class GetWarehousesQueryHandler : IRequestHandler<GetWarehousesQuery, IReadOnlyList<WarehouseDto>>
{
    private readonly IApplicationDbContext _context;

    public GetWarehousesQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<WarehouseDto>> Handle(GetWarehousesQuery request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        return await _context.Warehouses.AsNoTracking()
            .Where(item => item.CompanyId == companyId)
            .OrderBy(item => item.Code)
            .Select(item => new WarehouseDto { Id = item.Id, Code = item.Code, Name = item.Name })
            .ToListAsync(cancellationToken);
    }
}

[Authorize(Roles = RoleSets.InventoryWrite)]
public record SaveWarehouseCommand : IRequest<WarehouseDto>
{
    public int? Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;
}

public class SaveWarehouseCommandValidator : AbstractValidator<SaveWarehouseCommand>
{
    public SaveWarehouseCommandValidator()
    {
        RuleFor(command => command.Code).NotEmpty().MaximumLength(32);
        RuleFor(command => command.Name).NotEmpty().MaximumLength(200);
    }
}

public class SaveWarehouseCommandHandler : IRequestHandler<SaveWarehouseCommand, WarehouseDto>
{
    private readonly IApplicationDbContext _context;

    public SaveWarehouseCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<WarehouseDto> Handle(SaveWarehouseCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var code = request.Code.Trim().ToUpperInvariant();
        var name = request.Name.Trim();
        var duplicate = await _context.Warehouses.AnyAsync(
            item => item.CompanyId == companyId && item.Code == code && item.Id != (request.Id ?? 0),
            cancellationToken);
        if (duplicate)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Code), "Depo kodu zaten var.")]);
        }

        Warehouse warehouse;
        if (request.Id is int id)
        {
            var existing = await _context.Warehouses.SingleOrDefaultAsync(
                item => item.Id == id && item.CompanyId == companyId,
                cancellationToken);
            Guard.Against.NotFound(id, existing);
            warehouse = existing;
            warehouse.Code = code;
            warehouse.Name = name;
        }
        else
        {
            warehouse = new Warehouse { CompanyId = companyId, Code = code, Name = name };
            _context.Warehouses.Add(warehouse);
        }

        await _context.SaveChangesAsync(cancellationToken);
        return new WarehouseDto { Id = warehouse.Id, Code = warehouse.Code, Name = warehouse.Name };
    }
}

[Authorize(Roles = RoleSets.InventoryWrite)]
public record DeleteWarehouseCommand(int Id) : IRequest;

public class DeleteWarehouseCommandHandler : IRequestHandler<DeleteWarehouseCommand>
{
    private readonly IApplicationDbContext _context;

    public DeleteWarehouseCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(DeleteWarehouseCommand request, CancellationToken cancellationToken)
    {
        var companyId = await CompanyScope.RequireIdAsync(_context, cancellationToken);
        var warehouse = await _context.Warehouses.SingleOrDefaultAsync(
            item => item.Id == request.Id && item.CompanyId == companyId,
            cancellationToken);
        Guard.Against.NotFound(request.Id, warehouse);

        var used = await _context.StockDocuments.AnyAsync(item => item.WarehouseId == warehouse.Id || item.TargetWarehouseId == warehouse.Id, cancellationToken)
            || await _context.StockBalances.AnyAsync(item => item.WarehouseId == warehouse.Id && item.Quantity != 0, cancellationToken);
        if (used)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Id), "Hareket veya bakiyesi olan depo silinemez.")]);
        }

        var remaining = await _context.Warehouses.CountAsync(item => item.CompanyId == companyId, cancellationToken);
        if (remaining <= 1)
        {
            throw new ValidationException([new ValidationFailure(nameof(request.Id), "Son depo silinemez.")]);
        }

        var emptyBalances = await _context.StockBalances.Where(item => item.WarehouseId == warehouse.Id).ToListAsync(cancellationToken);
        _context.StockBalances.RemoveRange(emptyBalances);
        _context.Warehouses.Remove(warehouse);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
