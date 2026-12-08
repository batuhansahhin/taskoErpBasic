using Tasko.Application.Common.Interfaces;
using Tasko.Domain.Entities;
using FluentValidation.Results;
using ValidationException = Tasko.Application.Common.Exceptions.ValidationException;

namespace Tasko.Application.Parties;

internal static class DealerCredentials
{
    public static async Task ApplyAsync(
        IApplicationDbContext context,
        IDealerPasswordHasher hasher,
        Customer customer,
        bool isDealer,
        string? loginCode,
        string? password,
        CancellationToken cancellationToken)
    {
        if (!isDealer)
        {
            customer.IsB2BDealer = false;
            customer.DealerLoginCode = null;
            customer.DealerPasswordHash = null;
            return;
        }

        var code = loginCode?.Trim();
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new ValidationException([new ValidationFailure(nameof(Customer.DealerLoginCode), "Bayi giriş kodu zorunludur.")]);
        }

        if (code.Length > 50)
        {
            throw new ValidationException([new ValidationFailure(nameof(Customer.DealerLoginCode), "Giriş kodu en fazla 50 karakter olabilir.")]);
        }

        var taken = await context.Customers.AnyAsync(
            item => item.Id != customer.Id && item.DealerLoginCode == code,
            cancellationToken);
        if (taken)
        {
            throw new ValidationException([new ValidationFailure(nameof(Customer.DealerLoginCode), "Bu giriş kodu kullanılıyor.")]);
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            if (string.IsNullOrWhiteSpace(customer.DealerPasswordHash))
            {
                throw new ValidationException([new ValidationFailure("dealerPassword", "Bayi şifresi zorunludur.")]);
            }
        }
        else
        {
            if (password.Trim().Length < 6)
            {
                throw new ValidationException([new ValidationFailure("dealerPassword", "Bayi şifresi en az 6 karakter olmalı.")]);
            }

            customer.DealerPasswordHash = hasher.Hash(password.Trim());
        }

        customer.IsB2BDealer = true;
        customer.DealerLoginCode = code;
    }
}
