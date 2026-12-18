using System.Data.Common;
using Esox.SharpAndRusty.EntityFrameworkCore.Types;
using Esox.SharpAndRusty.Types;
using Microsoft.EntityFrameworkCore;

namespace Esox.SharpAndRusty.EntityFrameworkCore.Extensions;

/// <summary>
/// Provides helpers for executing Entity Framework Core operations as database results.
/// </summary>
public static class EntityFrameworkExecutionExtensions
{
    /// <summary>
    /// Executes an operation with its concrete context type and converts supported exceptions to <see cref="DbError" />.
    /// </summary>
    /// <typeparam name="TContext">The context type.</typeparam>
    /// <typeparam name="T">The operation result type.</typeparam>
    /// <param name="dbContext">The context used to execute the operation.</param>
    /// <param name="operation">The asynchronous operation to execute.</param>
    /// <param name="cancellationToken">The token checked before invoking the operation.</param>
    /// <returns>A result containing the operation value or a mapped database error.</returns>
    /// <exception cref="OperationCanceledException">The operation or cancellation token was cancelled.</exception>
    /// <remarks>The token is not passed to the operation. Invalid-operation exceptions propagate.</remarks>
    public static Task<Result<T, DbError>> ExecuteSafeAsync<TContext, T>(
        this TContext dbContext,
        Func<TContext, Task<T>> operation,
        CancellationToken cancellationToken = default)
        where TContext : DbContext =>
        ExecuteSafeAsync(dbContext, operation, cancellationToken, false);

    /// <summary>Executes an operation with optional invalid-operation exception mapping.</summary>
    /// <typeparam name="TContext">The context type.</typeparam>
    /// <typeparam name="T">The operation result type.</typeparam>
    /// <param name="dbContext">The context used to execute the operation.</param>
    /// <param name="operation">The asynchronous operation to execute.</param>
    /// <param name="cancellationToken">The token checked before invoking the operation, but not passed to it.</param>
    /// <param name="mapInvalidOperationExceptions">Whether to map all invalid-operation exceptions, including those from user code.</param>
    /// <returns>A result containing the operation value or a mapped database error.</returns>
    /// <exception cref="OperationCanceledException">The operation or cancellation token was cancelled.</exception>
    public static Task<Result<T, DbError>> ExecuteSafeAsync<TContext, T>(
        this TContext dbContext,
        Func<TContext, Task<T>> operation,
        CancellationToken cancellationToken,
        bool mapInvalidOperationExceptions)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(operation);

        return ExecuteSafeAsync(dbContext, (context, _) => operation(context), cancellationToken, mapInvalidOperationExceptions);
    }

    /// <summary>
    /// Executes a cancellation-aware operation with its concrete context type and converts supported exceptions to <see cref="DbError" />.
    /// </summary>
    /// <typeparam name="TContext">The context type.</typeparam>
    /// <typeparam name="T">The operation result type.</typeparam>
    /// <param name="dbContext">The context used to execute the operation.</param>
    /// <param name="operation">The asynchronous operation to execute.</param>
    /// <param name="cancellationToken">The token checked before and passed to the operation.</param>
    /// <returns>A result containing the operation value or a mapped database error.</returns>
    /// <exception cref="OperationCanceledException">The operation or cancellation token was cancelled.</exception>
    /// <remarks>Database and timeout exceptions are mapped; other exceptions, including invalid-operation exceptions, propagate.</remarks>
    public static Task<Result<T, DbError>> ExecuteSafeAsync<TContext, T>(
        this TContext dbContext,
        Func<TContext, CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken = default)
        where TContext : DbContext =>
        ExecuteSafeAsync(dbContext, operation, cancellationToken, false);

    /// <summary>Executes a cancellation-aware operation with optional invalid-operation exception mapping.</summary>
    /// <typeparam name="TContext">The context type.</typeparam>
    /// <typeparam name="T">The operation result type.</typeparam>
    /// <param name="dbContext">The context used to execute the operation.</param>
    /// <param name="operation">The asynchronous operation to execute.</param>
    /// <param name="cancellationToken">The token checked before and passed to the operation.</param>
    /// <param name="mapInvalidOperationExceptions">Whether to map all invalid-operation exceptions, including those from user code.</param>
    /// <returns>A result containing the operation value or a mapped database error.</returns>
    /// <exception cref="OperationCanceledException">The operation or cancellation token was cancelled.</exception>
    public static async Task<Result<T, DbError>> ExecuteSafeAsync<TContext, T>(
        this TContext dbContext,
        Func<TContext, CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken,
        bool mapInvalidOperationExceptions)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(operation);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var result = await operation(dbContext, cancellationToken).ConfigureAwait(false);
            return Result<T, DbError>.Ok(result);
        }
        catch (Exception ex) when (ex is DbException or DbUpdateException or TimeoutException ||
                                   (mapInvalidOperationExceptions && ex is InvalidOperationException))
        {
            return Result<T, DbError>.Err(DbError.FromException(ex));
        }
    }

    /// <summary>
    /// Executes a database operation and converts supported exceptions to <see cref="DbError" />.
    /// </summary>
    /// <typeparam name="T">The operation result type.</typeparam>
    /// <param name="dbContext">The context used to execute the operation.</param>
    /// <param name="operation">The asynchronous operation to execute.</param>
    /// <param name="cancellationToken">The token used to cancel the operation.</param>
    /// <returns>A result containing the operation value or a mapped database error.</returns>
    /// <exception cref="OperationCanceledException">The operation or cancellation token was cancelled.</exception>
    /// <remarks>The token is checked before invoking the operation but is not passed to it. Invalid-operation exceptions propagate.</remarks>
    public static Task<Result<T, DbError>> ExecuteSafeAsync<T>(
        this DbContext dbContext,
        Func<DbContext, Task<T>> operation,
        CancellationToken cancellationToken = default) =>
        ExecuteSafeAsync<DbContext, T>(dbContext, operation, cancellationToken, false);

    /// <summary>Executes an operation with optional invalid-operation exception mapping.</summary>
    /// <typeparam name="T">The operation result type.</typeparam>
    /// <param name="dbContext">The context used to execute the operation.</param>
    /// <param name="operation">The asynchronous operation to execute.</param>
    /// <param name="cancellationToken">The token checked before invoking the operation, but not passed to it.</param>
    /// <param name="mapInvalidOperationExceptions">Whether to map all invalid-operation exceptions, including those from user code.</param>
    /// <returns>A result containing the operation value or a mapped database error.</returns>
    /// <exception cref="OperationCanceledException">The operation or cancellation token was cancelled.</exception>
    public static Task<Result<T, DbError>> ExecuteSafeAsync<T>(
        this DbContext dbContext,
        Func<DbContext, Task<T>> operation,
        CancellationToken cancellationToken,
        bool mapInvalidOperationExceptions) =>
        ExecuteSafeAsync<DbContext, T>(dbContext, operation, cancellationToken, mapInvalidOperationExceptions);

    /// <summary>
    /// Executes a cancellation-aware database operation and converts supported exceptions to <see cref="DbError" />.
    /// </summary>
    /// <typeparam name="T">The operation result type.</typeparam>
    /// <param name="dbContext">The context used to execute the operation.</param>
    /// <param name="operation">The asynchronous operation to execute.</param>
    /// <param name="cancellationToken">The token checked before and passed to the operation.</param>
    /// <returns>A result containing the operation value or a mapped database error.</returns>
    /// <exception cref="OperationCanceledException">The operation or cancellation token was cancelled.</exception>
    /// <remarks>Database and timeout exceptions are mapped; other exceptions, including invalid-operation exceptions, propagate.</remarks>
    public static Task<Result<T, DbError>> ExecuteSafeAsync<T>(
        this DbContext dbContext,
        Func<DbContext, CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken = default) =>
        ExecuteSafeAsync<DbContext, T>(dbContext, operation, cancellationToken);

    /// <summary>Executes a cancellation-aware operation with optional invalid-operation exception mapping.</summary>
    /// <typeparam name="T">The operation result type.</typeparam>
    /// <param name="dbContext">The context used to execute the operation.</param>
    /// <param name="operation">The asynchronous operation to execute.</param>
    /// <param name="cancellationToken">The token checked before and passed to the operation.</param>
    /// <param name="mapInvalidOperationExceptions">Whether to map all invalid-operation exceptions, including those from user code.</param>
    /// <returns>A result containing the operation value or a mapped database error.</returns>
    /// <exception cref="OperationCanceledException">The operation or cancellation token was cancelled.</exception>
    public static Task<Result<T, DbError>> ExecuteSafeAsync<T>(
        this DbContext dbContext,
        Func<DbContext, CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken,
        bool mapInvalidOperationExceptions) =>
        ExecuteSafeAsync<DbContext, T>(dbContext, operation, cancellationToken, mapInvalidOperationExceptions);

    /// <summary>
    /// Saves pending changes and converts database exceptions to <see cref="DbError" />.
    /// </summary>
    /// <param name="dbContext">The context whose pending changes are saved.</param>
    /// <param name="cancellationToken">The token used to cancel the save operation.</param>
    /// <returns>A result containing the number of affected rows or a mapped database error.</returns>
    /// <exception cref="OperationCanceledException">The operation or cancellation token was cancelled.</exception>
    /// <remarks>Invalid-operation exceptions propagate, including exceptions raised by user hooks.</remarks>
    public static async Task<Result<int, DbError>> SaveChangesSafeAsync(
        this DbContext dbContext,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        return await dbContext
            .ExecuteSafeAsync((ctx, ct) => ctx.SaveChangesAsync(ct), cancellationToken)
            .ConfigureAwait(false);
    }
}