using Esox.SharpAndRusty.Types;

namespace Esox.SharpAndRusty.Extensions;

/// <summary>
///     Provides asynchronous collection extension methods for working with sequences of <see cref="Option{T}" /> and
///     <see cref="Result{T, E}" /> types.
/// </summary>
public static class AsyncCollectionExtensions
{
    extension<T>(IEnumerable<Task<Option<T>>> taskEnumerable)
    {
        /// <summary>
        ///     Asynchronously transforms a collection of option tasks into an option of a collection.
        ///     Returns <c>Some</c> containing all values if all options are <c>Some</c>; otherwise, returns <c>None</c>.
        /// </summary>
        /// <typeparam name="T">The type of values in the options.</typeparam>
        /// <param name="cancellationToken">A cancellation token to observe while waiting for tasks to complete.</param>
        /// <returns>
        ///     A task that represents the asynchronous operation. The task result contains:
        ///     <c>Some</c> with all values if all options are <c>Some</c>; otherwise, <c>None</c>.
        /// </returns>
        /// <remarks>
        ///     This operation short-circuits on the first <c>None</c> encountered.
        ///     Tasks are awaited in order, and the operation stops at the first <c>None</c>.
        /// </remarks>
        /// <exception cref="ArgumentNullException">Thrown when the task collection is null.</exception>
        /// <example>
        ///     <code>
        /// var tasks = userIds.Select(async id => await GetUserAsync(id));
        /// var allUsers = await tasks.SequenceAsync();
        /// // Some([user1, user2, ...]) or None if any lookup fails
        /// </code>
        /// </example>
        public async Task<Option<IEnumerable<T>>> SequenceAsync(
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(taskEnumerable);

            var results = new List<T>();

            foreach (var task in taskEnumerable)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var option = await task.ConfigureAwait(false);
                if (option is Option<T>.Some some)
                {
                    results.Add(some.Value);
                }
                else
                {
                    return new Option<IEnumerable<T>>.None();
                }
            }

            return new Option<IEnumerable<T>>.Some(results);
        }

        /// <summary>
        ///     Asynchronously collects all <c>Some</c> values from a collection of option tasks,
        ///     discarding any <c>None</c> values.
        /// </summary>
        /// <typeparam name="T">The type of values in the options.</typeparam>
        /// <param name="cancellationToken">A cancellation token to observe while waiting for tasks to complete.</param>
        /// <returns>
        ///     A task that represents the asynchronous operation. The task result contains
        ///     a collection with only the values from <c>Some</c> options.
        /// </returns>
        /// <remarks>
        ///     All tasks are awaited, and the operation continues even after encountering <c>None</c> values.
        /// </remarks>
        /// <exception cref="ArgumentNullException">Thrown when the task collection is null.</exception>
        /// <example>
        ///     <code>
        /// var tasks = userIds.Select(async id => await TryGetUserAsync(id));
        /// var availableUsers = await tasks.CollectSomeAsync();
        /// // Returns all users that were found
        /// </code>
        /// </example>
        public async Task<IEnumerable<T>> CollectSomeAsync(
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(taskEnumerable);

            var results = new List<T>();

            foreach (var task in taskEnumerable)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var option = await task.ConfigureAwait(false);
                if (option is Option<T>.Some some)
                {
                    results.Add(some.Value);
                }
            }

            return results;
        }
    }

    private static IList<T> MaterializeForParallel<T>(IEnumerable<T> source, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (source is IList<T> list)
        {
            return list;
        }

        var items = new List<T>();
        using var enumerator = source.GetEnumerator();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var hasNext = enumerator.MoveNext();
            cancellationToken.ThrowIfCancellationRequested();
            if (!hasNext)
            {
                return items;
            }

            items.Add(enumerator.Current);
        }
    }

    private static async Task<Option<IEnumerable<U>>> TraverseOptionsParallelCore<T, U>(
        IEnumerable<T> source,
        Func<T, CancellationToken, Task<Option<U>>> asyncSelector,
        ParallelOptions parallelOptions)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(asyncSelector);
        ArgumentNullException.ThrowIfNull(parallelOptions);

        var cancellationToken = parallelOptions.CancellationToken;
        var sourceList = MaterializeForParallel(source, cancellationToken);
        var results = new Option<U>[sourceList.Count];

        await Parallel.ForEachAsync(
            sourceList.Select((item, index) => (item, index)),
            parallelOptions,
            async (tuple, ct) =>
            {
                (var item, var index) = tuple;
                results[index] = await asyncSelector(item, ct).ConfigureAwait(false);
            }).ConfigureAwait(false);

        var values = new List<U>(sourceList.Count);
        foreach (var option in results)
        {
            if (option is Option<U>.Some some)
            {
                values.Add(some.Value);
            }
            else
            {
                return new Option<IEnumerable<U>>.None();
            }
        }

        return new Option<IEnumerable<U>>.Some(values);
    }

    private static async Task<Result<IEnumerable<U>, E>> TraverseResultsParallelCore<T, U, E>(
        IEnumerable<T> source,
        Func<T, CancellationToken, Task<Result<U, E>>> asyncSelector,
        ParallelOptions parallelOptions)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(asyncSelector);
        ArgumentNullException.ThrowIfNull(parallelOptions);

        var cancellationToken = parallelOptions.CancellationToken;
        var sourceList = MaterializeForParallel(source, cancellationToken);
        var results = new Result<U, E>[sourceList.Count];

        await Parallel.ForEachAsync(
            sourceList.Select((item, index) => (item, index)),
            parallelOptions,
            async (tuple, ct) =>
            {
                (var item, var index) = tuple;
                results[index] = await asyncSelector(item, ct).ConfigureAwait(false);
            }).ConfigureAwait(false);

        var values = new List<U>(sourceList.Count);
        foreach (var result in results)
        {
            if (result.TryGetValue(out var value))
            {
                values.Add(value);
            }
            else if (result.TryGetError(out var error))
            {
                return Result<IEnumerable<U>, E>.Err(error);
            }
        }

        return Result<IEnumerable<U>, E>.Ok(values);
    }

    extension<T>(IEnumerable<T> source)
    {
        /// <summary>
        ///     Sequentially maps each element through an async function that returns an option,
        ///     stopping at the first <c>None</c>.
        /// </summary>
        /// <typeparam name="U">The type of values in the resulting options.</typeparam>
        /// <param name="asyncSelector">An async function that transforms each element into an option.</param>
        /// <param name="cancellationToken">A token checked before processing each element.</param>
        /// <returns><c>Some</c> with all mapped values, or <c>None</c> if any operation returns <c>None</c>.</returns>
        /// <exception cref="ArgumentNullException">Thrown when the source or selector is null.</exception>
        public async Task<Option<IEnumerable<U>>> TraverseAsync<U>(
            Func<T, Task<Option<U>>> asyncSelector,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(asyncSelector);

            var values = new List<U>();
            foreach (var item in source)
            {
                cancellationToken.ThrowIfCancellationRequested();
                
                var option = await asyncSelector(item).ConfigureAwait(false);
                if (option is Option<U>.Some some)
                {
                    values.Add(some.Value);
                }
                else
                {
                    return new Option<IEnumerable<U>>.None();
                }
            }

            return new Option<IEnumerable<U>>.Some(values);
        }

        /// <summary>
        ///     Asynchronously maps each element of a collection through an async function that returns an option,
        ///     then sequences the results with parallel execution.
        ///     Returns <c>Some</c> containing all mapped values if all operations succeed; otherwise, returns <c>None</c>.
        /// </summary>
        /// <typeparam name="T">The type of elements in the source collection.</typeparam>
        /// <typeparam name="U">The type of values in the resulting options.</typeparam>
        /// <param name="asyncSelector">An async function that transforms each element into an option.</param>
        /// <param name="maxDegreeOfParallelism">
        /// The maximum number of concurrent operations.
        /// A value of -1 uses Environment.ProcessorCount.
        /// </param>
        /// <param name="cancellationToken">A cancellation token to observe while waiting for tasks to complete.</param>
        /// <returns>
        ///     A task that represents the asynchronous operation. The task result contains:
        ///     <c>Some</c> with all transformed values if all operations succeed; otherwise, <c>None</c>.
        /// </returns>
        /// <remarks>
        ///     This operation processes elements in parallel for better performance with I/O-bound operations.
        ///     The order of results matches the order of the input collection.
        ///     Unlike the sequential version, <c>None</c> does not short-circuit execution.
        ///     Cancellation is observed while materializing a non-list source and during parallel execution.
        /// </remarks>
        /// <exception cref="ArgumentNullException">Thrown when the source or selector is null.</exception>
        /// <example>
        ///     <code>
        /// var userIds = Enumerable.Range(1, 100);
        /// var result = await userIds.TraverseParallelAsync(
        ///     async id => await GetUserFromApiAsync(id),
        ///     maxDegreeOfParallelism: 10);
        /// </code>
        /// </example>
        public async Task<Option<IEnumerable<U>>> TraverseParallelAsync<U>(
            Func<T, Task<Option<U>>> asyncSelector,
            int maxDegreeOfParallelism = -1,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(asyncSelector);

            return await TraverseOptionsParallelCore(
                source,
                (item, _) => asyncSelector(item),
                new ParallelOptions
                {
                    MaxDegreeOfParallelism = maxDegreeOfParallelism,
                    CancellationToken = cancellationToken
                }).ConfigureAwait(false);
        }

        /// <summary>Maps elements in parallel with a selector that observes the loop's cancellation token.</summary>
        /// <typeparam name="U">The type of values in the resulting options.</typeparam>
        /// <param name="asyncSelector">An async function that transforms each element into an option.</param>
        /// <returns>A task containing <c>Some</c> with values in input order, or <c>None</c> if any operation returns <c>None</c>.</returns>
        public Task<Option<IEnumerable<U>>> TraverseParallelAsync<U>(
            Func<T, CancellationToken, Task<Option<U>>> asyncSelector) =>
            TraverseOptionsParallelCore(source, asyncSelector, new ParallelOptions());

        /// <summary>Maps elements in parallel with a selector that observes the loop's cancellation token.</summary>
        /// <typeparam name="U">The type of values in the resulting options.</typeparam>
        /// <param name="asyncSelector">An async function that transforms each element into an option.</param>
        /// <param name="cancellationToken">A token observed during enumeration and parallel execution.</param>
        /// <returns>A task containing <c>Some</c> with values in input order, or <c>None</c> if any operation returns <c>None</c>.</returns>
        public Task<Option<IEnumerable<U>>> TraverseParallelAsync<U>(
            Func<T, CancellationToken, Task<Option<U>>> asyncSelector,
            CancellationToken cancellationToken) =>
            TraverseOptionsParallelCore(source, asyncSelector, new ParallelOptions { CancellationToken = cancellationToken });

        /// <summary>Maps elements in parallel with a selector that observes the loop's cancellation token.</summary>
        /// <typeparam name="U">The type of values in the resulting options.</typeparam>
        /// <param name="asyncSelector">An async function that transforms each element into an option.</param>
        /// <param name="maxDegreeOfParallelism">The maximum number of concurrent operations.</param>
        /// <returns>A task containing <c>Some</c> with values in input order, or <c>None</c> if any operation returns <c>None</c>.</returns>
        public Task<Option<IEnumerable<U>>> TraverseParallelAsync<U>(
            Func<T, CancellationToken, Task<Option<U>>> asyncSelector,
            int maxDegreeOfParallelism) =>
            TraverseOptionsParallelCore(source, asyncSelector, new ParallelOptions { MaxDegreeOfParallelism = maxDegreeOfParallelism });

        /// <summary>
        ///     Maps elements in parallel using a selector that observes the loop's cancellation token.
        /// </summary>
        /// <typeparam name="U">The type of values in the resulting options.</typeparam>
        /// <param name="asyncSelector">An async function that transforms each element into an option.</param>
        /// <param name="parallelOptions">Options that configure concurrency and cancellation.</param>
        /// <returns><c>Some</c> with values in input order, or <c>None</c> if any operation returns <c>None</c>.</returns>
        /// <remarks>The selector's token is canceled when the caller cancels or another iteration throws. Cancellation is cooperative; a running enumeration step cannot be interrupted.</remarks>
        /// <exception cref="ArgumentNullException">Thrown when the source, selector, or options are null.</exception>
        public Task<Option<IEnumerable<U>>> TraverseParallelAsync<U>(
            Func<T, CancellationToken, Task<Option<U>>> asyncSelector,
            ParallelOptions parallelOptions) =>
            TraverseOptionsParallelCore(source, asyncSelector, parallelOptions);

        /// <summary>
        ///     Asynchronously maps each element of a collection through an async function that returns a result,
        ///     then sequences the results.
        ///     Returns <c>Ok</c> containing all mapped values if all operations succeed;
        ///     otherwise, returns <c>Err</c> with the first error encountered.
        /// </summary>
        /// <typeparam name="T">The type of elements in the source collection.</typeparam>
        /// <typeparam name="U">The type of success values in the resulting results.</typeparam>
        /// <typeparam name="E">The type of error values in the resulting results.</typeparam>
        /// <param name="asyncSelector">An async function that transforms each element into a result.</param>
        /// <param name="cancellationToken">A cancellation token to observe while waiting for tasks to complete.</param>
        /// <returns>
        ///     A task that represents the asynchronous operation. The task result contains:
        ///     <c>Ok</c> with all transformed values if all operations succeed;
        ///     otherwise, <c>Err</c> with the first error encountered.
        /// </returns>
        /// <remarks>
        ///     This operation short-circuits on the first <c>Err</c> returned by the selector.
        ///     Elements are processed sequentially to maintain order and enable short-circuiting.
        ///     Cancellation is observed before processing each element and propagates as an exception.
        /// </remarks>
        /// <exception cref="ArgumentNullException">Thrown when the source or selector is null.</exception>
        /// <example>
        ///     <code>
        /// var strings = new[] { "1", "2", "3" };
        /// var result = await strings.TraverseAsync&lt;string, int, string&gt;(
        ///     async s => await ParseIntAsync(s));
        /// // Ok([1, 2, 3]) or Err("Parse error: ...")
        /// </code>
        /// </example>
        public async Task<Result<IEnumerable<U>, E>> TraverseAsync<U, E>(
            Func<T, Task<Result<U, E>>> asyncSelector,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(asyncSelector);

            var values = new List<U>();

            foreach (var item in source)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var result = await asyncSelector(item).ConfigureAwait(false);
                if (result.TryGetValue(out var value))
                {
                    values.Add(value);
                }
                else if (result.TryGetError(out var error))
                {
                    return Result<IEnumerable<U>, E>.Err(error);
                }
            }

            return Result<IEnumerable<U>, E>.Ok(values);
        }

        /// <summary>
        ///     Asynchronously maps each element of a collection through an async function that returns a result,
        ///     then sequences the results with parallel execution.
        ///     Returns <c>Ok</c> containing all mapped values if all operations succeed;
        ///     otherwise, returns <c>Err</c> with the first error encountered.
        /// </summary>
        /// <typeparam name="T">The type of elements in the source collection.</typeparam>
        /// <typeparam name="U">The type of success values in the resulting results.</typeparam>
        /// <typeparam name="E">The type of error values in the resulting results.</typeparam>
        /// <param name="asyncSelector">An async function that transforms each element into a result.</param>
        /// <param name="maxDegreeOfParallelism">
        /// The maximum number of concurrent operations.
        /// A value of -1 uses Environment.ProcessorCount.
        /// </param>
        /// <param name="cancellationToken">A cancellation token to observe while waiting for tasks to complete.</param>
        /// <returns>
        ///     A task that represents the asynchronous operation. The task result contains:
        ///     <c>Ok</c> with all transformed values if all operations succeed;
        ///     otherwise, <c>Err</c> with the first error encountered.
        /// </returns>
        /// <remarks>
        ///     This operation processes elements in parallel for better performance with I/O-bound operations.
        ///     The order of results matches the order of the input collection, and the first error is chosen in input order.
        ///     Unlike the sequential version, an <c>Err</c> does not short-circuit execution.
        ///     Cancellation is observed while materializing a non-list source and during parallel execution, and propagates as an exception.
        /// </remarks>
        /// <exception cref="ArgumentNullException">Thrown when the source or selector is null.</exception>
        /// <example>
        ///     <code>
        /// var urls = GetUrls();
        /// var result = await urls.TraverseParallelAsync(
        ///     async url => await FetchDataAsync(url),
        ///     maxDegreeOfParallelism: 10);
        /// </code>
        /// </example>
        public async Task<Result<IEnumerable<U>, E>> TraverseParallelAsync<U, E>(
            Func<T, Task<Result<U, E>>> asyncSelector,
            int maxDegreeOfParallelism = -1,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(asyncSelector);

            return await TraverseResultsParallelCore(
                source,
                (item, _) => asyncSelector(item),
                new ParallelOptions
                {
                    MaxDegreeOfParallelism = maxDegreeOfParallelism,
                    CancellationToken = cancellationToken
                }).ConfigureAwait(false);
        }

        /// <summary>Maps elements in parallel with a selector that observes the loop's cancellation token.</summary>
        /// <typeparam name="U">The type of success values in the resulting results.</typeparam>
        /// <typeparam name="E">The type of error values in the resulting results.</typeparam>
        /// <param name="asyncSelector">An async function that transforms each element into a result.</param>
        /// <returns>A task containing <c>Ok</c> with values in input order, or the first <c>Err</c> in input order.</returns>
        public Task<Result<IEnumerable<U>, E>> TraverseParallelAsync<U, E>(
            Func<T, CancellationToken, Task<Result<U, E>>> asyncSelector) =>
            TraverseResultsParallelCore(source, asyncSelector, new ParallelOptions());

        /// <summary>Maps elements in parallel with a selector that observes the loop's cancellation token.</summary>
        /// <typeparam name="U">The type of success values in the resulting results.</typeparam>
        /// <typeparam name="E">The type of error values in the resulting results.</typeparam>
        /// <param name="asyncSelector">An async function that transforms each element into a result.</param>
        /// <param name="cancellationToken">A token observed during enumeration and parallel execution.</param>
        /// <returns>A task containing <c>Ok</c> with values in input order, or the first <c>Err</c> in input order.</returns>
        public Task<Result<IEnumerable<U>, E>> TraverseParallelAsync<U, E>(
            Func<T, CancellationToken, Task<Result<U, E>>> asyncSelector,
            CancellationToken cancellationToken) =>
            TraverseResultsParallelCore(source, asyncSelector, new ParallelOptions { CancellationToken = cancellationToken });

        /// <summary>Maps elements in parallel with a selector that observes the loop's cancellation token.</summary>
        /// <typeparam name="U">The type of success values in the resulting results.</typeparam>
        /// <typeparam name="E">The type of error values in the resulting results.</typeparam>
        /// <param name="asyncSelector">An async function that transforms each element into a result.</param>
        /// <param name="maxDegreeOfParallelism">The maximum number of concurrent operations.</param>
        /// <returns>A task containing <c>Ok</c> with values in input order, or the first <c>Err</c> in input order.</returns>
        public Task<Result<IEnumerable<U>, E>> TraverseParallelAsync<U, E>(
            Func<T, CancellationToken, Task<Result<U, E>>> asyncSelector,
            int maxDegreeOfParallelism) =>
            TraverseResultsParallelCore(source, asyncSelector, new ParallelOptions { MaxDegreeOfParallelism = maxDegreeOfParallelism });

        /// <summary>
        ///     Maps elements in parallel using a selector that observes the loop's cancellation token.
        /// </summary>
        /// <typeparam name="U">The type of success values in the resulting results.</typeparam>
        /// <typeparam name="E">The type of error values in the resulting results.</typeparam>
        /// <param name="asyncSelector">An async function that transforms each element into a result.</param>
        /// <param name="parallelOptions">Options that configure concurrency and cancellation.</param>
        /// <returns><c>Ok</c> with values in input order, or the first <c>Err</c> in input order.</returns>
        /// <remarks>The selector's token is canceled when the caller cancels or another iteration throws. An <c>Err</c> does not cancel other iterations. Cancellation is cooperative; a running enumeration step cannot be interrupted.</remarks>
        /// <exception cref="ArgumentNullException">Thrown when the source, selector, or options are null.</exception>
        public Task<Result<IEnumerable<U>, E>> TraverseParallelAsync<U, E>(
            Func<T, CancellationToken, Task<Result<U, E>>> asyncSelector,
            ParallelOptions parallelOptions) =>
            TraverseResultsParallelCore(source, asyncSelector, parallelOptions);
    }


    extension<T, E>(IEnumerable<Task<Result<T, E>>> resultTasks)
    {
        /// <summary>
        ///     Asynchronously collects all <c>Ok</c> values from a collection of result tasks,
        ///     discarding any <c>Err</c> values.
        /// </summary>
        /// <typeparam name="T">The type of success values in the results.</typeparam>
        /// <typeparam name="E">The type of error values in the results.</typeparam>
        /// <param name="cancellationToken">A cancellation token to observe while waiting for tasks to complete.</param>
        /// <returns>
        ///     A task that represents the asynchronous operation. The task result contains
        ///     a collection with only the values from <c>Ok</c> results.
        /// </returns>
        /// <remarks>
        ///     All tasks are awaited, and the operation continues even after encountering <c>Err</c> values.
        /// </remarks>
        /// <exception cref="ArgumentNullException">Thrown when the task collection is null.</exception>
        /// <example>
        ///     <code>
        /// var tasks = operations.Select(async op => await ExecuteAsync(op));
        /// var successes = await tasks.CollectOkAsync();
        /// ProcessResults(successes);
        /// </code>
        /// </example>
        public async Task<IEnumerable<T>> CollectOkAsync(
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(resultTasks);

            var successes = new List<T>();

            foreach (var task in resultTasks)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var result = await task.ConfigureAwait(false);
                if (result.TryGetValue(out var value))
                {
                    successes.Add(value);
                }
            }

            return successes;
        }

        /// <summary>
        ///     Asynchronously transforms a collection of result tasks into a result of a collection.
        ///     Returns <c>Ok</c> containing all values if all results are <c>Ok</c>; otherwise, returns <c>Err</c> with the first
        ///     error.
        /// </summary>
        /// <typeparam name="T">The type of success values in the results.</typeparam>
        /// <typeparam name="E">The type of error values in the results.</typeparam>
        /// <param name="cancellationToken">A cancellation token to observe while waiting for tasks to complete.</param>
        /// <returns>
        ///     A task that represents the asynchronous operation. The task result contains:
        ///     <c>Ok</c> with all values if all results are <c>Ok</c>; otherwise, <c>Err</c> with the first error encountered.
        /// </returns>
        /// <remarks>
        ///     This operation short-circuits on the first <c>Err</c> encountered.
        ///     Tasks are awaited in order, and the operation stops at the first <c>Err</c>.
        ///     Cancellation is observed before awaiting each task and propagates as an exception.
        /// </remarks>
        /// <exception cref="ArgumentNullException">Thrown when the task collection is null.</exception>
        /// <example>
        ///     <code>
        /// var tasks = new[] { 
        ///     Task.FromResult(Result&lt;int, string&gt;.Ok(1)),
        ///     Task.FromResult(Result&lt;int, string&gt;.Ok(2))
        /// };
        /// var result = await tasks.SequenceAsync();
        /// // Ok([1, 2]) or Err("error message")
        /// </code>
        /// </example>
        public async Task<Result<IEnumerable<T>, E>> SequenceAsync(
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(resultTasks);

            var results = new List<T>();

            foreach (var task in resultTasks)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var result = await task.ConfigureAwait(false);
                if (result.TryGetValue(out var value))
                {
                    results.Add(value);
                }
                else if (result.TryGetError(out var error))
                {
                    return Result<IEnumerable<T>, E>.Err(error);
                }
            }

            return Result<IEnumerable<T>, E>.Ok(results);
        }

        /// <summary>
        ///     Asynchronously collects all <c>Err</c> values from a collection of result tasks,
        ///     discarding any <c>Ok</c> values.
        /// </summary>
        /// <typeparam name="T">The type of success values in the results.</typeparam>
        /// <typeparam name="E">The type of error values in the results.</typeparam>
        /// <param name="cancellationToken">A cancellation token to observe while waiting for tasks to complete.</param>
        /// <returns>
        ///     A task that represents the asynchronous operation. The task result contains
        ///     a collection with only the errors from <c>Err</c> results.
        /// </returns>
        /// <remarks>
        ///     All tasks are awaited, and the operation continues even after encountering <c>Ok</c> values.
        /// </remarks>
        /// <exception cref="ArgumentNullException">Thrown when the task collection is null.</exception>
        /// <example>
        ///     <code>
        /// var tasks = operations.Select(async op => await ExecuteAsync(op));
        /// var allErrors = await tasks.CollectErrAsync();
        /// LogErrors(allErrors);
        /// </code>
        /// </example>
        public async Task<IEnumerable<E>> CollectErrAsync(
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(resultTasks);

            var errors = new List<E>();

            foreach (var task in resultTasks)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var result = await task.ConfigureAwait(false);
                if (result.TryGetError(out var error))
                {
                    errors.Add(error);
                }
            }

            return errors;
        }

        /// <summary>
        ///     Asynchronously partitions a collection of result tasks into two collections:
        ///     one containing all <c>Ok</c> values, and one containing all <c>Err</c> values.
        /// </summary>
        /// <typeparam name="T">The type of success values in the results.</typeparam>
        /// <typeparam name="E">The type of error values in the results.</typeparam>
        /// <param name="cancellationToken">A cancellation token to observe while waiting for tasks to complete.</param>
        /// <returns>
        ///     A task that represents the asynchronous operation. The task result contains
        ///     a tuple with a list of all values from <c>Ok</c> results and a list of all errors from <c>Err</c> results.
        /// </returns>
        /// <remarks>
        ///     All tasks are awaited, and both successes and failures are collected.
        /// </remarks>
        /// <exception cref="ArgumentNullException">Thrown when the task collection is null.</exception>
        /// <example>
        ///     <code>
        /// var tasks = operations.Select(async op => await ExecuteAsync(op));
        /// var (successes, failures) = await tasks.PartitionResultsAsync();
        /// 
        /// Console.WriteLine($"Succeeded: {successes.Count}");
        /// Console.WriteLine($"Failed: {failures.Count}");
        /// LogErrors(failures);
        /// ProcessResults(successes);
        /// </code>
        /// </example>
        public async Task<(List<T> successes, List<E> failures)> PartitionResultsAsync(
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(resultTasks);

            var successes = new List<T>();
            var failures = new List<E>();

            foreach (var task in resultTasks)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var result = await task.ConfigureAwait(false);
                if (result.TryGetValue(out var value))
                {
                    successes.Add(value);
                }
                else if (result.TryGetError(out var error))
                {
                    failures.Add(error);
                }
            }

            return (successes, failures);
        }
    }
}