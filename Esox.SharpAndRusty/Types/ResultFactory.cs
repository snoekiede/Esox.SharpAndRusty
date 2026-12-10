using Esox.SharpAndRusty.Extensions;

namespace Esox.SharpAndRusty.Types;

/// <summary>
///     Provides convenient factories for results without specifying the result type on the containing class.
/// </summary>
public static class Result
{
    /// <summary>
    ///     Creates a successful result with no meaningful value and an <see cref="Error" /> error type.
    /// </summary>
    public static Result<Unit, Error> Ok() => Result<Unit, Error>.Ok(Unit.Value);

    /// <summary>
    ///     Creates a successful result with no meaningful value and the specified error type.
    /// </summary>
    /// <typeparam name="E">The error type.</typeparam>
    public static Result<Unit, E> Ok<E>() => Result<Unit, E>.Ok(Unit.Value);

    /// <summary>
    ///     Executes a function, capturing any exception as the error of the result.
    /// </summary>
    /// <typeparam name="T">The success value type.</typeparam>
    /// <param name="func">The function to execute.</param>
    /// <returns>The function's result, or the thrown exception.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="func" /> is null.</exception>
    public static Result<T, Exception> Try<T>(Func<T> func) => TryExtensions.Try(func);

    /// <summary>
    ///     Executes a function, mapping any exception to the specified error type.
    /// </summary>
    /// <typeparam name="T">The success value type.</typeparam>
    /// <typeparam name="E">The error type.</typeparam>
    /// <param name="func">The function to execute.</param>
    /// <param name="errorMapper">The function used to map exceptions.</param>
    /// <returns>The function's result, or the mapped error.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static Result<T, E> Try<T, E>(Func<T> func, Func<Exception, E> errorMapper) =>
        TryExtensions.Try(func, errorMapper);

    /// <summary>
    ///     Executes an asynchronous function, capturing exceptions other than cancellation as result errors.
    /// </summary>
    /// <typeparam name="T">The success value type.</typeparam>
    /// <param name="asyncFunc">The function to execute.</param>
    /// <returns>The function's result, or the thrown exception.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="asyncFunc" /> is null.</exception>
    /// <exception cref="OperationCanceledException">Thrown if the function is cancelled.</exception>
    public static Task<Result<T, Exception>> TryAsync<T>(Func<Task<T>> asyncFunc) =>
        TryExtensions.TryAsync(asyncFunc);

    /// <summary>
    ///     Executes an asynchronous function, capturing exceptions other than cancellation as result errors.
    /// </summary>
    /// <typeparam name="T">The success value type.</typeparam>
    /// <param name="asyncFunc">The function to execute.</param>
    /// <param name="cancellationToken">A token checked before the function is invoked.</param>
    /// <returns>The function's result, or the thrown exception.</returns>
    /// <remarks>Cancellation is propagated. The token is not passed to the function or observed after it starts.</remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="asyncFunc" /> is null.</exception>
    /// <exception cref="OperationCanceledException">Thrown if cancellation is requested or the function throws it.</exception>
    public static Task<Result<T, Exception>> TryAsync<T>(
        Func<Task<T>> asyncFunc, CancellationToken cancellationToken) =>
        TryExtensions.TryAsync(asyncFunc, cancellationToken);

    /// <summary>
    ///     Executes an asynchronous function, mapping exceptions other than cancellation to the specified error type.
    /// </summary>
    /// <typeparam name="T">The success value type.</typeparam>
    /// <typeparam name="E">The error type.</typeparam>
    /// <param name="asyncFunc">The function to execute.</param>
    /// <param name="errorMapper">The function used to map exceptions.</param>
    /// <returns>The function's result, or the mapped error.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="OperationCanceledException">Thrown if the function is cancelled.</exception>
    public static Task<Result<T, E>> TryAsync<T, E>(Func<Task<T>> asyncFunc, Func<Exception, E> errorMapper) =>
        TryExtensions.TryAsync(asyncFunc, errorMapper);

    /// <summary>
    ///     Executes an asynchronous function, mapping exceptions other than cancellation to the specified error type.
    /// </summary>
    /// <typeparam name="T">The success value type.</typeparam>
    /// <typeparam name="E">The error type.</typeparam>
    /// <param name="asyncFunc">The function to execute.</param>
    /// <param name="errorMapper">The function used to map exceptions.</param>
    /// <param name="cancellationToken">A token checked before the function is invoked.</param>
    /// <returns>The function's result, or the mapped error.</returns>
    /// <remarks>Cancellation is propagated. The token is not passed to the function or observed after it starts.</remarks>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="OperationCanceledException">Thrown if cancellation is requested or the function throws it.</exception>
    public static Task<Result<T, E>> TryAsync<T, E>(
        Func<Task<T>> asyncFunc, Func<Exception, E> errorMapper, CancellationToken cancellationToken) =>
        TryExtensions.TryAsync(asyncFunc, errorMapper, cancellationToken);
}
