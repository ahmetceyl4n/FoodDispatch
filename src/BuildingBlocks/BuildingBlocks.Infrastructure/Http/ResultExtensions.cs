using BuildingBlocks.Domain;
using Microsoft.AspNetCore.Http;

namespace BuildingBlocks.Infrastructure.Http;

public static class ResultExtensions
{
    // Başarısız bir Result'ı RFC 9457 ProblemDetails yanıtına çevirir.
    // ErrorType → HTTP durum kodu eşlemesi tek yerde: Validation 400, NotFound 404, Conflict 409, Unauthorized 401, Forbidden 403, Unavailable 503, diğerleri 500.
    public static IResult ToProblem(this Result result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.IsSuccess)
            throw new InvalidOperationException("Başarılı bir sonuç ProblemDetails'e çevrilemez.");

        var error = result.Error;
        var extensions = new Dictionary<string, object?> { ["code"] = error.Code };

        if (error is ValidationError validation)
            return TypedResults.ValidationProblem(validation.Errors, title: error.Message, extensions: extensions);

        var status = error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.Unavailable => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError,
        };

        return TypedResults.Problem(statusCode: status, title: error.Message, extensions: extensions);
    }
}
