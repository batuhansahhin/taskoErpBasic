using Tasko.Application.Common.Exceptions;
using Tasko.Domain.Entities;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Tasko.Web.Infrastructure;

/// <summary>
/// Converts well-known application exceptions into RFC 9110-compliant <see cref="ProblemDetails"/> responses,
/// mapping <see cref="ValidationException"/> → 400, <see cref="NotFoundException"/> → 404,
/// <see cref="UnauthorizedAccessException"/> → 401, and <see cref="ForbiddenAccessException"/> → 403.
/// Unrecognised exceptions are not handled and fall through to the default middleware.
/// </summary>
public class ProblemDetailsExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (statusCode, problemDetails) = exception switch
        {
            ValidationException ve => (StatusCodes.Status400BadRequest, (ProblemDetails)new ValidationProblemDetails(ve.Errors)
            {
                Status = StatusCodes.Status400BadRequest,
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1"
            }),
            NotFoundException ne => (StatusCodes.Status404NotFound, new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.5",
                Title = "The specified resource was not found.",
                Detail = ne.Message
            }),
            BadHttpRequestException bad => (bad.StatusCode, new ProblemDetails
            {
                Status = bad.StatusCode,
                Title = "Bad Request",
                Detail = bad.Message,
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1"
            }),
            UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Unauthorized",
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.2"
            }),
            ConflictException conflict => (StatusCodes.Status409Conflict, new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = conflict.Message,
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.10"
            }),
            ForbiddenAccessException => (StatusCodes.Status403Forbidden, new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Forbidden",
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.4"
            }),
            _ => (-1, null)
        };

        // İstemci bağlantıyı kestiyse gürültü üretilmez.
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            return problemDetails is not null;
        }

        if (problemDetails is null)
        {
            // Beklenmeyen hata: tam döküm Error olarak yazılır; yanıtı varsayılan işleyici (500) üretir.
            await SystemLogging.WriteAsync(httpContext, SystemLogLevels.Error, exception.Message, exception.ToString(),
                StatusCodes.Status500InternalServerError, exception.GetType().Name);
            return false;
        }

        await SystemLogging.WriteAsync(
            httpContext,
            SystemLogLevels.Warning,
            exception is ValidationException ? "Doğrulama hatası." : exception.Message,
            exception is ValidationException validationException ? SystemLogging.Flatten(validationException.Errors) : null,
            statusCode,
            exception.GetType().Name);

        httpContext.Response.StatusCode = statusCode;
        if (problemDetails is ValidationProblemDetails validation)
        {
            await httpContext.Response.WriteAsJsonAsync(validation, cancellationToken);
        }
        else
        {
            await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);
        }

        return true;
    }
}
