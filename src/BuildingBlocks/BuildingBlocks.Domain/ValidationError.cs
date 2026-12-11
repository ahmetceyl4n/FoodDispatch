namespace BuildingBlocks.Domain;

// Birden çok alan hatasını tek bir Error olarak taşır: { "Name": ["Ad boş olamaz."], "Price": [...] }.
// API bunu alan bazında 400 ValidationProblem'e çevirir.
public sealed record ValidationError(IReadOnlyDictionary<string, string[]> Errors)
    : Error("Validation.Failed", "Bir veya daha fazla alan geçersiz.", ErrorType.Validation);
