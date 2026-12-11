using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BuildingBlocks.Infrastructure.Http;

// Aynı aggregate'e eşzamanlı iki kayıttan ikincisi DbUpdateConcurrencyException alır (ADR-0009).
// Bu beklenen bir durum: kullanıcıya 409 döner, "veriyi yeniden yükleyip tekrar dene" anlamında.
public sealed class ConcurrencyExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DbUpdateConcurrencyException)
            return false; // Başka exception'lar varsayılan 500 akışına düşer.

        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Kayıt bu arada başka bir işlemle değişti. Güncel hali yükleyip tekrar deneyin.",
                Extensions = { ["code"] = "Concurrency.Conflict" },
            },
        });
    }
}
