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
    ///     Converts this option to a result, invoking the error factory only when it is not <see cref="Some" />.
    /// </summary>
    /// <typeparam name="E">The type of the error value.</typeparam>
    /// <param name="errorFactory">The factory used to produce an error when the option has no value.</param>
    /// <returns>An Ok containing the value, including null, or an Err containing the factory's error.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="errorFactory" /> is null.</exception>
    /// <remarks>Exceptions from the error factory propagate to the caller.</remarks>
    public Result<T, E> OkOrElse<E>(Func<E> errorFactory)
    {
        ArgumentNullException.ThrowIfNull(errorFactory);
        return this is Some some ? Result<T, E>.Ok(some.Value) : Result<T, E>.Err(errorFactory());
    }

    /// <summary>
    ///     Converts this option to a result, using the supplied error when it is not <see cref="Some" />.
    /// </summary>
    /// <param name="error">The error to return when the option has no value.</param>
    /// <returns>An Ok containing the value, including null, or an Err containing the supplied error.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="error" /> is null.</exception>
    public Result<T, Error> ToResult(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return this is Some some ? Result<T, Error>.Ok(some.Value) : Result<T, Error>.Err(error);
    }

    /// <summary>
    ///     Converts this option to a result, invoking the error factory only when it is not <see cref="Some" />.
    /// </summary>
    /// <param name="errorFactory">The factory used to produce an error when the option has no value.</param>
    /// <returns>An Ok containing the value, including null, or an Err containing the factory's error.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="errorFactory" /> is null.</exception>
    /// <remarks>Exceptions from the error factory propagate to the caller.</remarks>
    public Result<T, Error> ToResult(Func<Error> errorFactory) => OkOrElse(errorFactory);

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