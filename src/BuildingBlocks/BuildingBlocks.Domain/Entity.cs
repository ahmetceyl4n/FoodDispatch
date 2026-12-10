namespace BuildingBlocks.Domain;

// Entity kimliğiyle tanınır: aynı tipte ve aynı Id'ye sahip iki nesne, alanları farklı olsa bile aynı entity'dir.
public abstract class Entity<TId> : IEquatable<Entity<TId>>
    where TId : notnull
{
    public TId Id { get; protected set; } = default!;

    public bool Equals(Entity<TId>? other) =>
        other is not null &&
        GetType() == other.GetType() &&   // Aynı Id'li ama farklı tipte iki entity eşit sayılmaz.
        EqualityComparer<TId>.Default.Equals(Id, other.Id);

    public override bool Equals(object? obj) => Equals(obj as Entity<TId>);

    public override int GetHashCode() => HashCode.Combine(GetType(), Id);
}
