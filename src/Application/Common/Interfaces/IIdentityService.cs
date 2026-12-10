using Tasko.Application.Common.Models;

namespace Tasko.Application.Common.Interfaces;

public interface IIdentityService
{
    Task<string?> GetUserNameAsync(string userId);

    /// <summary>Panel kullanıcısı sayısı (vitrin müşterileri hariç).</summary>
    Task<int> CountUsersAsync();

    Task<bool> IsInRoleAsync(string userId, string role);

    Task<bool> AuthorizeAsync(string userId, string policyName);

    Task<(Result Result, string UserId)> CreateUserAsync(string userName, string password);

    Task<Result> DeleteUserAsync(string userId);
}
