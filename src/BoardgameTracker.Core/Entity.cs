namespace BoardgameTracker.Core;

/// <summary>Identity is fixed by construction. Only uninitialized instances lack a key.</summary>
public abstract class Entity<TKey> : IEquatable<Entity<TKey>> where TKey : struct {
    protected abstract TKey? Identity { get; }

    public bool Equals(Entity<TKey>? other)
        => ReferenceEquals(this, other)
            || other is not null && GetType() == other.GetType()
            && Identity is TKey key && other.Identity is TKey otherKey
            && EqualityComparer<TKey>.Default.Equals(key, otherKey);

    public sealed override bool Equals(object? obj)
        => Equals(obj as Entity<TKey>);

    public sealed override int GetHashCode()
        => Identity is TKey key ? HashCode.Combine(GetType(), key)
            : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);

    public static bool operator ==(Entity<TKey>? left, Entity<TKey>? right)
        => Equals(left, right);

    public static bool operator !=(Entity<TKey>? left, Entity<TKey>? right)
        => !Equals(left, right);
}
