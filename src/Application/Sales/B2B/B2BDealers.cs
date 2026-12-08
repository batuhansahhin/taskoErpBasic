using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Sales.B2B;

internal static class B2BDealers
{
    public static async Task<Customer> RequireAsync(IApplicationDbContext context, int customerId, CancellationToken cancellationToken)
    {
        var customer = await context.Customers
            .SingleOrDefaultAsync(item => item.Id == customerId && item.IsB2BDealer, cancellationToken);
        if (customer is null)
        {
            throw new ValidationException([new ValidationFailure("session", "Bayi oturumu geçersiz.")]);
        }

        return customer;
    }
}
