using Esox.SharpAndRusty.Extensions;
using Esox.SharpAndRusty.Types;

namespace Esox.SharpAndRusty.Tests.Extensions;

public class ParallelTraversalCancellationTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task PreCanceledTraversal_DoesNotEnumerateOrCallSelector(bool resultTraversal, bool tokenAware)
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var enumerated = false;
        var selected = false;
        IEnumerable<int> Source()
        {
            enumerated = true;
            yield return 1;
        }

        Task<Option<int>> OptionSelector(int item) { selected = true; return Task.FromResult<Option<int>>(new Option<int>.Some(item)); }
        Task<Result<int, string>> ResultSelector(int item) { selected = true; return Task.FromResult(Result<int, string>.Ok(item)); }

        Task traversal = (resultTraversal, tokenAware) switch
        {
            (false, false) => Source().TraverseParallelAsync(OptionSelector, cancellationToken: cts.Token),
            (false, true) => Source().TraverseParallelAsync((item, _) => OptionSelector(item), cancellationToken: cts.Token),
            (true, false) => Source().TraverseParallelAsync(ResultSelector, cancellationToken: cts.Token),
            _ => Source().TraverseParallelAsync((item, _) => ResultSelector(item), cancellationToken: cts.Token)
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => traversal);
        Assert.False(enumerated);
        Assert.False(selected);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task CancellationDuringEnumeration_StopsAndDisposesEnumerator(bool resultTraversal, bool tokenAware)
    {
        using var cts = new CancellationTokenSource();
        var steps = 0;
        var disposed = false;
        IEnumerable<int> Source()
        {
            try
            {
                steps++;
                cts.Cancel();
                yield return 1;
                steps++;
                yield return 2;
            }
            finally { disposed = true; }
        }

        Task<Option<int>> OptionSelector(int _) => throw new InvalidOperationException("Selector must not run.");
        Task<Result<int, string>> ResultSelector(int _) => throw new InvalidOperationException("Selector must not run.");
        Task traversal = (resultTraversal, tokenAware) switch
        {
            (false, false) => Source().TraverseParallelAsync(OptionSelector, cancellationToken: cts.Token),
            (false, true) => Source().TraverseParallelAsync((item, _) => OptionSelector(item), cancellationToken: cts.Token),
            (true, false) => Source().TraverseParallelAsync(ResultSelector, cancellationToken: cts.Token),
            _ => Source().TraverseParallelAsync((item, _) => ResultSelector(item), cancellationToken: cts.Token)
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => traversal);
        Assert.Equal(1, steps);
        Assert.True(disposed);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SelectorException_CancelsOtherIteration(bool resultTraversal)
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var canceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        async Task<int> Execute(int item, CancellationToken token)
        {
            if (item == 0)
            {
                started.SetResult();
                try { await Task.Delay(Timeout.InfiniteTimeSpan, token); }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    canceled.SetResult();
                    throw;
                }
            }
            await started.Task.WaitAsync(timeout.Token);
            throw new InvalidOperationException("selector failed");
        }

        var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = 2, CancellationToken = timeout.Token };
        Task traversal = resultTraversal
            ? new[] { 0, 1 }.TraverseParallelAsync(async (item, token) => Result<int, string>.Ok(await Execute(item, token)), parallelOptions)
            : new[] { 0, 1 }.TraverseParallelAsync(async (item, token) => (Option<int>)new Option<int>.Some(await Execute(item, token)), parallelOptions);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => traversal.WaitAsync(timeout.Token));
        Assert.Equal("selector failed", exception.Message);
        await canceled.Task.WaitAsync(timeout.Token);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CallerCancellation_ReachesSelector(bool resultTraversal)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var observed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<int> Execute(int item, CancellationToken token)
        {
            started.SetResult();
            try { await Task.Delay(Timeout.InfiniteTimeSpan, token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                observed.SetResult();
                throw;
            }
            return item;
        }

        Task traversal = resultTraversal
            ? new[] { 1 }.TraverseParallelAsync(async (item, token) => Result<int, string>.Ok(await Execute(item, token)), cancellationToken: cts.Token)
            : new[] { 1 }.TraverseParallelAsync(async (item, token) => (Option<int>)new Option<int>.Some(await Execute(item, token)), cancellationToken: cts.Token);

        await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => traversal.WaitAsync(TimeSpan.FromSeconds(10)));
        await observed.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task TokenAwareTraversal_PreservesOrderAndFirstError()
    {
        var source = new[] { 1, 2, 3 };
        var option = await source.TraverseParallelAsync((item, _) => Task.FromResult<Option<int>>(new Option<int>.Some(item * 2)));
        var result = await source.TraverseParallelAsync((item, _) => Task.FromResult(item == 1
            ? Result<int, string>.Ok(item)
            : Result<int, string>.Err($"error {item}")));

        Assert.Equal(new[] { 2, 4, 6 }, Assert.IsType<Option<IEnumerable<int>>.Some>(option).Value);
        Assert.True(result.TryGetError(out var error));
        Assert.Equal("error 2", error);
    }

    [Fact]
    public async Task TokenAwareTraversal_ValidatesArguments()
    {
        IEnumerable<int> nullSource = null!;
        Func<int, CancellationToken, Task<Option<int>>> optionSelector = (_, _) => Task.FromResult<Option<int>>(new Option<int>.Some(1));
        Func<int, CancellationToken, Task<Result<int, string>>> resultSelector = (_, _) => Task.FromResult(Result<int, string>.Ok(1));
        Func<int, CancellationToken, Task<Option<int>>> nullOptionSelector = null!;
        Func<int, CancellationToken, Task<Result<int, string>>> nullResultSelector = null!;

        Assert.Equal("source", (await Assert.ThrowsAsync<ArgumentNullException>(() => nullSource.TraverseParallelAsync(optionSelector))).ParamName);
        Assert.Equal("source", (await Assert.ThrowsAsync<ArgumentNullException>(() => nullSource.TraverseParallelAsync(resultSelector))).ParamName);
        Assert.Equal("asyncSelector", (await Assert.ThrowsAsync<ArgumentNullException>(() => Array.Empty<int>().TraverseParallelAsync(nullOptionSelector))).ParamName);
        Assert.Equal("asyncSelector", (await Assert.ThrowsAsync<ArgumentNullException>(() => Array.Empty<int>().TraverseParallelAsync(nullResultSelector))).ParamName);
    }

    [Fact]
    public async Task TokenAwareTraversal_NoneAndError_DoNotCancelOtherIterations()
    {
        var optionCalls = 0;
        var resultCalls = 0;
        var source = new[] { 1, 2, 3 };
        var option = await source.TraverseParallelAsync((item, token) =>
        {
            token.ThrowIfCancellationRequested();
            Interlocked.Increment(ref optionCalls);
            return Task.FromResult<Option<int>>(item == 1 ? new Option<int>.None() : new Option<int>.Some(item));
        }, 1);
        var result = await source.TraverseParallelAsync((item, token) =>
        {
            token.ThrowIfCancellationRequested();
            Interlocked.Increment(ref resultCalls);
            return Task.FromResult(item == 1 ? Result<int, string>.Err("error") : Result<int, string>.Ok(item));
        }, 1);

        Assert.True(option.IsNone());
        Assert.True(result.IsFailure);
        Assert.Equal(3, optionCalls);
        Assert.Equal(3, resultCalls);
    }
}
