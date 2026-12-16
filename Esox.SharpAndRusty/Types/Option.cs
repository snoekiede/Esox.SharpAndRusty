// ReSharper disable HeapView.ObjectAllocation
// ReSharper disable HeapView.ObjectAllocation.Evident
namespace Esox.SharpAndRusty.Types;

/// <summary>
/// Represents either a value of type <typeparamref name="T" /> or no value.
/// </summary>
/// <typeparam name="T">The type of the optional value.</typeparam>
public abstract record Option<T>
{
    private Option()
    {
    }

    /// <summary>
    ///     Gets whether this option contains a value, including a null value in an explicit <see cref="Some" />.
    /// </summary>
    public bool HasValue => this is Some;

    /// <summary>
    ///     Gets whether this option is empty.
    /// </summary>
    public bool IsEmpty => this is None;

    /// <summary>
    ///     Returns the contained value, or the specified default if this option is empty.
    /// </summary>
    /// <param name="defaultValue">The value to return when this option is empty.</param>
    /// <returns>The contained value or the specified default.</returns>
    public T UnwrapOr(T defaultValue) => this is Some some ? some.Value : defaultValue;

    /// <summary>
    ///     Returns the contained value, or invokes a factory if this option is empty.
    /// </summary>
    /// <param name="defaultFactory">The factory used when this option is empty.</param>
    /// <returns>The contained value or the value produced by the factory.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="defaultFactory" /> is null.</exception>
    public T UnwrapOrElse(Func<T> defaultFactory)
    {
        ArgumentNullException.ThrowIfNull(defaultFactory);
        return this is Some some ? some.Value : defaultFactory();
    }

    /// <summary>
    ///     Implicitly converts a value of type <typeparamref name="T" /> to an <see cref="Option{T}.Some" />.
    ///     For reference types, null values are converted to <see cref="Option{T}.None" />.
    /// </summary>
    /// <param name="value">The value to wrap.</param>
    /// <returns>An <see cref="Option{T}" /> containing the value, or <see cref="Option{T}.None" /> if the value is null.</returns>
    public static implicit operator Option<T>(T value) =>
        // ReSharper disable once HeapView.ObjectAllocation.Evident
        value is null ? new None() : new Some(value);

    /// <summary>
    /// Represents an option containing a value.
    /// </summary>
    /// <param name="Value">The contained value.</param>
    public sealed record Some(T Value) : Option<T>;

    /// <summary>
    /// Represents an option without a value.
    /// </summary>
    public sealed record None : Option<T>;
}