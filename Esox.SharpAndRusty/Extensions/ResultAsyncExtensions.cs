using Esox.SharpAndRusty.Types;

namespace Esox.SharpAndRusty.Extensions;

/// <summary>
///     Provides async extension methods for the Result type, enabling seamless integration with async/await patterns.
/// </summary>
public static class ResultAsyncExtensions
{
    extension<T, E>(Task<Result<T, E>> resultTask)
    {
        /// <summary>
        ///     Transforms the success value of a Task-wrapped result using the specified mapper function.
        ///     This overload awaits the result task before applying the mapper.
        /// </summary>
        /// <typeparam name="T">The type of the original success value.</typeparam>
        /// <typeparam name="E">The type of the error value.</typeparam>
        /// <typeparam name="U">The type of the transformed success value.</typeparam>
        /// <param name="mapper">A function to transform the success value.</param>
        /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
        /// <returns>A task containing the transformed result.</returns>
        /// <exception cref="ArgumentNullException">Thrown when resultTask or mapper is null.</exception>
        /// <exception cref="OperationCanceledException">Thrown when the operation is cancelled via the cancellation token.</exception>
        /// <example>
        ///     <code>
        /// var result = await GetUserAsync(userId, ct)
        ///     .MapAsync(user => user.Email, ct);
        /// </code>
        /// </example>
        public async Task<Result<U, E>> MapAsync<U>(
            Func<T, U> mapper,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(mapper, nameof(mapper));
            ArgumentNullException.ThrowIfNull(resultTask, nameof(resultTask));

            var result = await resultTask.ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();
            return result.Map(mapper);
        }

        /// <summary>Awaits a result and maps its success value with an asynchronous operation that may throw.</summary>
        /// <typeparam name="U">The type of the mapped value.</typeparam>
        /// <param name="asyncMapper">The asynchronous function to apply to a success value.</param>
        /// <param name="exceptionToErrorMapper">Converts mapper exceptions into error values.</param>
        /// <param name="cancellationToken">A token checked before and after the mapper; it is not passed to either delegate.</param>
        /// <returns>The mapped result or the original or converted error.</returns>
        /// <exception cref="ArgumentNullException">Thrown when the task or either delegate is null.</exception>
        /// <exception cref="OperationCanceledException">Thrown when cancellation is requested or the mapper is cancelled.</exception>
        /// <remarks>Exceptions from the input task or error mapper propagate unchanged. The token does not cancel the input task or interrupt the mapper.</remarks>
        [System.Diagnostics.CodeAnalysis.SuppressMessage("API Design", "RS0027", Justification = "The token-aware overload requires an explicit token and a different delegate arity.")]
        public async Task<Result<U, E>> TryMapAsync<U>(
            Func<T, Task<U>> asyncMapper,
            Func<Exception, E> exceptionToErrorMapper,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(resultTask);
            ArgumentNullException.ThrowIfNull(asyncMapper);
            ArgumentNullException.ThrowIfNull(exceptionToErrorMapper);

            var result = await resultTask.ConfigureAwait(false);
            return await result.TryMapAsync(asyncMapper, exceptionToErrorMapper, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>Awaits a result and maps its success value with a cancellation-aware asynchronous operation.</summary>
        /// <typeparam name="U">The type of the mapped value.</typeparam>
        /// <param name="asyncMapper">The mapper, receiving the success value and cancellation token.</param>
        /// <param name="exceptionToErrorMapper">Converts non-cancellation mapper exceptions into error values.</param>
        /// <param name="cancellationToken">A token checked before and after the mapper and passed to it.</param>
        /// <returns>The mapped result or the original or converted error.</returns>
        /// <exception cref="ArgumentNullException">Thrown when the task or either delegate is null.</exception>
        /// <exception cref="OperationCanceledException">Thrown when cancellation is requested or the mapper is canceled.</exception>
        /// <remarks>The input task is awaited without cancellation; the mapper must observe the token to cancel in progress.</remarks>
        public async Task<Result<U, E>> TryMapAsync<U>(
            Func<T, CancellationToken, Task<U>> asyncMapper,
            Func<Exception, E> exceptionToErrorMapper,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(resultTask);
            ArgumentNullException.ThrowIfNull(asyncMapper);
            ArgumentNullException.ThrowIfNull(exceptionToErrorMapper);

            var result = await resultTask.ConfigureAwait(false);
            return await result.TryMapAsync(asyncMapper, exceptionToErrorMapper, cancellationToken).ConfigureAwait(false);
        }
    }

    extension<T, E>(Result<T, E> result)
    {
        /// <summary>
        ///     Transforms the success value of a result using an async mapper function.
        ///     The mapper is only invoked if the result is successful.
        /// </summary>
        /// <typeparam name="T">The type of the original success value.</typeparam>
        /// <typeparam name="E">The type of the error value.</typeparam>
        /// <typeparam name="U">The type of the transformed success value.</typeparam>
        /// <param name="asyncMapper">An async function to transform the success value.</param>
        /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
        /// <returns>A task containing the transformed result.</returns>
        /// <exception cref="ArgumentNullException">Thrown when asyncMapper is null.</exception>
        /// <exception cref="OperationCanceledException">Thrown when the operation is cancelled via the cancellation token.</exception>
        /// <example>
        ///     <code>
        /// var result = await userResult
        ///     .MapAsync(async user => await LoadUserDetailsAsync(user, ct), ct);
        /// </code>
        /// </example>
        public async Task<Result<U, E>> MapAsync<U>(
            Func<T, Task<U>> asyncMapper,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(asyncMapper);
            cancellationToken.ThrowIfCancellationRequested();

            if (!result.TryGetValue(out var value))
            {
                if (result.TryGetError(out var error))
                {
                    return Result<U, E>.Err(error);
                }

                throw new InvalidOperationException("Result is neither success nor failure.");
            }

            var mappedValue = await asyncMapper(value).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return Result<U, E>.Ok(mappedValue);
        }

        /// <summary>Maps a success value with an asynchronous operation that may throw.</summary>
        /// <typeparam name="U">The type of the mapped value.</typeparam>
        /// <param name="asyncMapper">The asynchronous function to apply to a success value.</param>
        /// <param name="exceptionToErrorMapper">Converts mapper exceptions into error values.</param>
        /// <param name="cancellationToken">A token checked before and after the mapper; it is not passed to either delegate.</param>
        /// <returns>The mapped result or the original or converted error.</returns>
        /// <exception cref="ArgumentNullException">Thrown when either delegate is null.</exception>
        /// <exception cref="OperationCanceledException">Thrown when cancellation is requested or the mapper is cancelled.</exception>
        /// <remarks>Only mapper exceptions other than cancellation are converted. Exceptions from the error mapper propagate unchanged.</remarks>
        [System.Diagnostics.CodeAnalysis.SuppressMessage("API Design", "RS0027", Justification = "The token-aware overload requires an explicit token and a different delegate arity.")]
        public async Task<Result<U, E>> TryMapAsync<U>(
            Func<T, Task<U>> asyncMapper,
            Func<Exception, E> exceptionToErrorMapper,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(asyncMapper);
            ArgumentNullException.ThrowIfNull(exceptionToErrorMapper);
            cancellationToken.ThrowIfCancellationRequested();

            if (!result.TryGetValue(out var value))
            {
                if (result.TryGetError(out var error))
                {
                    return Result<U, E>.Err(error);
                }

                throw new InvalidOperationException("Result is neither success nor failure.");
            }

            U mappedValue;
            try
            {
                mappedValue = await asyncMapper(value).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                return Result<U, E>.Err(exceptionToErrorMapper(ex));
            }

            cancellationToken.ThrowIfCancellationRequested();
            return Result<U, E>.Ok(mappedValue);
        }

        /// <summary>Maps a success value with a cancellation-aware asynchronous operation.</summary>
        /// <typeparam name="U">The type of the mapped value.</typeparam>
        /// <param name="asyncMapper">The mapper, receiving the success value and cancellation token.</param>
        /// <param name="exceptionToErrorMapper">Converts non-cancellation mapper exceptions into error values.</param>
        /// <param name="cancellationToken">A token checked before and after the mapper and passed to it.</param>
        /// <returns>The mapped result or the original or converted error.</returns>
        /// <exception cref="ArgumentNullException">Thrown when either delegate is null.</exception>
        /// <exception cref="OperationCanceledException">Thrown when cancellation is requested or the mapper is canceled.</exception>
        /// <remarks>The mapper must observe the token to cancel in progress; error-mapper exceptions propagate unchanged.</remarks>
        public async Task<Result<U, E>> TryMapAsync<U>(
            Func<T, CancellationToken, Task<U>> asyncMapper,
            Func<Exception, E> exceptionToErrorMapper,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(asyncMapper);
            ArgumentNullException.ThrowIfNull(exceptionToErrorMapper);

            return await result.TryMapAsync(value => asyncMapper(value, cancellationToken), exceptionToErrorMapper, cancellationToken)
                .ConfigureAwait(false);
        }

        /// <summary>
        ///     Chains together a result with an async operation that returns a result.
        ///     The async binder is only invoked if the result is successful.
        /// </summary>
        /// <typeparam name="T">The type of the original success value.</typeparam>
        /// <typeparam name="E">The type of the error value.</typeparam>
        /// <typeparam name="U">The type of the success value in the result returned by the async binder.</typeparam>
        /// <param name="asyncBinder">An async function that takes the success value and returns a new result.</param>
        /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
        /// <returns>A task containing the result from the async binder, or the original error.</returns>
        /// <exception cref="ArgumentNullException">Thrown when asyncBinder is null.</exception>
        /// <exception cref="OperationCanceledException">Thrown when the operation is cancelled via the cancellation token.</exception>
        /// <example>
        ///     <code>
        /// var result = await userResult
        ///     .BindAsync(async user => await SaveUserAsync(user, ct), ct);
        /// </code>
        /// </example>
        public async Task<Result<U, E>> BindAsync<U>(
            Func<T, Task<Result<U, E>>> asyncBinder,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(asyncBinder);
            cancellationToken.ThrowIfCancellationRequested();

            if (!result.TryGetValue(out var value))
            {
                if (result.TryGetError(out var error))
                {
                    return Result<U, E>.Err(error);
                }

                throw new InvalidOperationException("Result is neither success nor failure.");
            }

            var bindResult = await asyncBinder(value).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return bindResult;
        }
    }


    extension<T, E>(Task<Result<T, E>> resultTask)
    {
        /// <summary>
        ///     Chains together a Task-wrapped result with another operation that returns a result.
        ///     This overload awaits the result task before applying the binder.
        /// </summary>
        /// <typeparam name="T">The type of the original success value.</typeparam>
        /// <typeparam name="E">The type of the error value.</typeparam>
        /// <typeparam name="U">The type of the success value in the result returned by the binder.</typeparam>
        /// <param name="binder">A function that takes the success value and returns a new result.</param>
        /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
        /// <returns>A task containing the result from the binder, or the original error.</returns>
        /// <exception cref="ArgumentNullException">Thrown when resultTask or binder is null.</exception>
        /// <exception cref="OperationCanceledException">Thrown when the operation is cancelled via the cancellation token.</exception>
        /// <example>
        ///     <code>
        /// var result = await GetUserAsync(userId, ct)
        ///     .BindAsync(user => ValidateUser(user), ct);
        /// </code>
        /// </example>
        public async Task<Result<U, E>> BindAsync<U>(
            Func<T, Result<U, E>> binder,
            CancellationToken cancellationToken = default)
        {
            if (resultTask is null)
            {
                throw new ArgumentNullException(nameof(resultTask));
            }

            if (binder is null)
            {
                throw new ArgumentNullException(nameof(binder));
            }

            var result = await resultTask.ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return result.Bind(binder);
        }
    }


    /// <param name="resultTask">The task containing the result to bind.</param>
    /// <typeparam name="T">The type of the original success value.</typeparam>
    /// <typeparam name="E">The type of the error value.</typeparam>
    extension<T, E>(Task<Result<T, E>> resultTask)
    {
        /// <summary>
        ///     Chains together two Task-wrapped results.
        ///     Both the result task and the binder return tasks that need to be awaited.
        /// </summary>
        /// <typeparam name="U">The type of the success value in the result returned by the async binder.</typeparam>
        /// <param name="asyncBinder">An async function that takes the success value and returns a task containing a new result.</param>
        /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
        /// <returns>A task containing the result from the async binder, or the original error.</returns>
        /// <exception cref="ArgumentNullException">Thrown when resultTask or asyncBinder is null.</exception>
        /// <exception cref="OperationCanceledException">Thrown when the operation is cancelled via the cancellation token.</exception>
        /// <example>
        ///     <code>
        /// var result = await GetUserAsync(userId, ct)
        ///     .BindAsync(async user => await ValidateAndSaveUserAsync(user, ct), ct);
        /// </code>
        /// </example>
        public async Task<Result<U, E>> BindAsync<U>(
            Func<T, Task<Result<U, E>>> asyncBinder,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(asyncBinder, nameof(asyncBinder));
            ArgumentNullException.ThrowIfNull(resultTask, nameof(resultTask));

            var result = await resultTask.ConfigureAwait(false);
            return await result.BindAsync(asyncBinder, cancellationToken);
        }

        /// <summary>
        ///     Transforms the error value of a Task-wrapped result using the specified error mapper function.
        /// </summary>
        /// <typeparam name="E2">The type of the transformed error value.</typeparam>
        /// <param name="errorMapper">A function to transform the error value.</param>
        /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
        /// <returns>A task containing the result with transformed error type.</returns>
        /// <exception cref="ArgumentNullException">Thrown when resultTask or errorMapper is null.</exception>
        /// <exception cref="OperationCanceledException">Thrown when the operation is cancelled via the cancellation token.</exception>
        /// <example>
        ///     <code>
        /// var result = await GetUserAsync(userId, ct)
        ///     .MapErrorAsync(errorMsg => new UserNotFoundException(errorMsg), ct);
        /// </code>
        /// </example>
        public async Task<Result<T, E2>> MapErrorAsync<E2>(
            Func<E, E2> errorMapper,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(errorMapper, nameof(errorMapper));
            ArgumentNullException.ThrowIfNull(resultTask, nameof(resultTask));

            var result = await resultTask.ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return result.MapError(errorMapper);
        }

        /// <summary>
        ///     Executes async actions on both success and failure of a Task-wrapped result without transforming it.
        /// </summary>
        /// <param name="onSuccess">Async action to execute if the result is successful.</param>
        /// <param name="onFailure">Async action to execute if the result is a failure.</param>
        /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
        /// <returns>A task containing the original result unchanged.</returns>
        /// <exception cref="ArgumentNullException">Thrown when resultTask, onSuccess, or onFailure is null.</exception>
        /// <exception cref="OperationCanceledException">Thrown when the operation is cancelled via the cancellation token.</exception>
        /// <example>
        ///     <code>
        /// var result = await GetUserAsync(userId, ct)
        ///     .TapAsync(
        ///         onSuccess: async user => await LogSuccessAsync(user, ct),
        ///         onFailure: async error => await LogErrorAsync(error, ct),
        ///         ct
        ///     );
        /// </code>
        /// </example>
        public async Task<Result<T, E>> TapAsync(
            Func<T, Task> onSuccess,
            Func<E, Task> onFailure,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(resultTask, nameof(resultTask));
            ArgumentNullException.ThrowIfNull(onSuccess, nameof(onSuccess));
            ArgumentNullException.ThrowIfNull(onFailure, nameof(onFailure));

            var result = await resultTask.ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            if (result.IsSuccess && result.TryGetValue(out var value))
            {
                await onSuccess(value).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
            }
            else if (result.TryGetError(out var error))
            {
                await onFailure(error).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
            }

            return result;
        }

        /// <summary>
        ///     Validates the success value of a Task-wrapped result against a predicate, switching to the failure track
        ///     when the predicate is false. A failed result is returned unchanged and the predicate is not called.
        /// </summary>
        /// <param name="predicate">The condition the success value must satisfy.</param>
        /// <param name="errorFactory">Creates the error from the offending value when the predicate returns false.</param>
        /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
        /// <returns>A task containing the original result, or a failure when the predicate does not hold.</returns>
        /// <exception cref="ArgumentNullException">Thrown when resultTask, predicate, or errorFactory is null.</exception>
        /// <exception cref="OperationCanceledException">Thrown when the operation is cancelled via the cancellation token.</exception>
        /// <example>
        ///     <code>
        /// var result = await GetUserAsync(userId, ct)
        ///     .EnsureAsync(u => u.IsActive, u => $"User {u.Id} is inactive", ct);
        /// </code>
        /// </example>
        public async Task<Result<T, E>> EnsureAsync(
            Func<T, bool> predicate,
            Func<T, E> errorFactory,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(resultTask, nameof(resultTask));
            ArgumentNullException.ThrowIfNull(predicate, nameof(predicate));
            ArgumentNullException.ThrowIfNull(errorFactory, nameof(errorFactory));

            var result = await resultTask.ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            return result.Ensure(predicate, errorFactory);
        }

        /// <summary>
        ///     Validates the success value of a Task-wrapped result against an asynchronous predicate, switching to the
        ///     failure track when the predicate is false. A failed result is returned unchanged and the predicate is not called.
        /// </summary>
        /// <param name="predicate">The asynchronous condition the success value must satisfy.</param>
        /// <param name="errorFactory">Creates the error from the offending value when the predicate returns false.</param>
        /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
        /// <returns>A task containing the original result, or a failure when the predicate does not hold.</returns>
        /// <exception cref="ArgumentNullException">Thrown when resultTask, predicate, or errorFactory is null.</exception>
        /// <exception cref="OperationCanceledException">Thrown when the operation is cancelled via the cancellation token.</exception>
        public async Task<Result<T, E>> EnsureAsync(
            Func<T, Task<bool>> predicate,
            Func<T, E> errorFactory,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(resultTask, nameof(resultTask));
            ArgumentNullException.ThrowIfNull(predicate, nameof(predicate));
            ArgumentNullException.ThrowIfNull(errorFactory, nameof(errorFactory));

            var result = await resultTask.ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            if (!result.TryGetValue(out var value))
            {
                return result;
            }

            var holds = await predicate(value).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            return holds ? result : Result<T, E>.Err(errorFactory(value));
        }

        /// <summary>
        ///     Provides an alternative result from an async function if the Task-wrapped result is a failure.
        /// </summary>
        /// <param name="asyncAlternative">An async function that produces an alternative result based on the error.</param>
        /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
        /// <returns>A task containing the original result if successful; otherwise, the alternative result.</returns>
        /// <exception cref="ArgumentNullException">Thrown when resultTask or asyncAlternative is null.</exception>
        /// <exception cref="OperationCanceledException">Thrown when the operation is cancelled via the cancellation token.</exception>
        /// <example>
        ///     <code>
        /// var result = await GetUserFromCacheAsync(userId, ct)
        ///     .OrElseAsync(async error => await GetUserFromDatabaseAsync(userId, ct), ct);
        /// </code>
        /// </example>
        public async Task<Result<T, E>> OrElseAsync(
            Func<E, Task<Result<T, E>>> asyncAlternative,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(asyncAlternative, nameof(asyncAlternative));
            ArgumentNullException.ThrowIfNull(resultTask, nameof(resultTask));
            
            var result = await resultTask.ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            if (result.IsSuccess)
            {
                return result;
            }

            result.TryGetError(out var error);
            var alternativeResult = await asyncAlternative(error!).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return alternativeResult;
        }
    }

    extension<T, E>(IEnumerable<Task<Result<T, E>>> resultTasks)
    {
        /// <summary>
        ///     Combines multiple Task-wrapped results into a single result containing a collection of values.
        ///     All tasks are awaited concurrently. If any result is an error, returns the first error encountered.
        /// </summary>
        /// <typeparam name="T">The type of the success values.</typeparam>
        /// <typeparam name="E">The type of the error value.</typeparam>
        /// <param name="cancellationToken">A cancellation token that can be used to cancel the operation.</param>
        /// <returns>
        ///     A task containing a result with all success values if all results are successful;
        ///     otherwise, the first error encountered.
        /// </returns>
        /// <exception cref="ArgumentNullException">Thrown when resultTasks is null.</exception>
        /// <exception cref="OperationCanceledException">Thrown when the operation is cancelled via the cancellation token.</exception>
        /// <example>
        ///     <code>
        /// var userTasks = userIds.Select(id => GetUserAsync(id, ct));
        /// var combined = await userTasks.CombineAsync(ct);
        /// // All succeed: Ok([User1, User2, User3])
        /// // Any fail: Err("User 2 not found")
        /// </code>
        /// </example>
        public async Task<Result<IEnumerable<T>, E>> CombineAsync(
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(resultTasks, nameof(resultTasks));

            var results = await Task.WhenAll(resultTasks).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            return results.Combine();
        }
    }
}