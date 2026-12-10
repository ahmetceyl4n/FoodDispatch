namespace BuildingBlocks.Domain;

public enum ErrorType
{
    None,
    Validation, // 400: girdi geçersiz (boş ad, negatif fiyat)
    NotFound,   // 404: aranan şey yok
    Conflict,   // 409: mevcut durumla çelişiyor (aynı isimde ürün, ürünsüz restoranı açmak)
    Failure,    // 500: beklenmeyen ama yakalanmış hata
}

public sealed record Error(string Code, string Message, ErrorType Type)
{
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.None);

    public static Error Validation(string code, string message) => new(code, message, ErrorType.Validation);
    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound);
    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict);
    public static Error Failure(string code, string message) => new(code, message, ErrorType.Failure);
}
