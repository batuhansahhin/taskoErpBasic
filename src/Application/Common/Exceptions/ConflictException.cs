namespace Tasko.Application.Common.Exceptions;

/// <summary>Kayıt zaten var (ör. aynı e-posta); 409 döner, mesaj kullanıcıya gösterilir.</summary>
public class ConflictException : Exception
{
    public ConflictException(string message) : base(message) { }
}
