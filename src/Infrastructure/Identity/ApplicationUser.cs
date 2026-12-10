using Microsoft.AspNetCore.Identity;

namespace Tasko.Infrastructure.Identity;

public class ApplicationUser : IdentityUser
{
    /// <summary>Geçici veya varsayılan parolayla açılan hesap; parola değişene kadar panel API'si kapalıdır.</summary>
    public bool MustChangePassword { get; set; }
}
