using System.Reflection;
using BuildingBlocks.Domain;
using FluentValidation;
using MediatR;

namespace BuildingBlocks.Infrastructure.Behaviors;

// Her command/query handler'dan önce çalışır. Request'in validator'ı varsa çalıştırır;
// hata varsa handler'a hiç gitmeden Result.Failure(ValidationError) döner (exception fırlatmaz).
public sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    // TResponse, Result ya da Result<T> olabilir. Doğru tipte "başarısız sonuç" üreten fonksiyon
    // her TResponse için bir kez (reflection ile) kurulur ve saklanır.
    private static readonly Func<Error, TResponse> CreateFailure = BuildFailureFactory();

    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (!validators.Any())
            return await next(cancellationToken);

        var context = new ValidationContext<TRequest>(request);
        var results = await Task.WhenAll(validators.Select(v => v.ValidateAsync(context, cancellationToken)));

        var errors = results
            .SelectMany(r => r.Errors)
            .GroupBy(f => f.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(f => f.ErrorMessage).Distinct().ToArray());

        return errors.Count == 0
            ? await next(cancellationToken)
            : CreateFailure(new ValidationError(errors));
    }

    private static Func<Error, TResponse> BuildFailureFactory()
    {
        if (typeof(TResponse) == typeof(Result))
            return error => (TResponse)Result.Failure(error);

        // Result<T> için Result.Failure<T>(error) metodunu bul ve T ile kapat.
        var valueType = typeof(TResponse).GetGenericArguments()[0];
        var failure = typeof(Result)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(Result.Failure) && m.IsGenericMethodDefinition)
            .MakeGenericMethod(valueType);

        return error => (TResponse)failure.Invoke(null, [error])!;
    }
}
