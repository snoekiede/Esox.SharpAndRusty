using Esox.SharpAndRusty.Extensions;
using Esox.SharpAndRusty.Types;

namespace Esox.SharpAndRusty.Tests.Extensions;

public class ResultTryMapAsyncTests
{
    private static Task<Result<U, E>> Map<T, E, U>(Result<T, E> result, bool taskReceiver,
        Func<T, Task<U>> mapper, Func<Exception, E> errorMapper, CancellationToken token = default) =>
        taskReceiver ? Task.FromResult(result).TryMapAsync(mapper, errorMapper, token) : result.TryMapAsync(mapper, errorMapper, token);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Success_MapsOnceAndPreservesNull(bool taskReceiver)
    {
        var calls = 0;
        var result = await Map<int, string, string?>(Result<int, string>.Ok(42), taskReceiver,
            value => { calls++; Assert.Equal(42, value); return Task.FromResult<string?>(null); },
            _ => throw new InvalidOperationException("unexpected"));
        Assert.True(result.TryGetValue(out var value));
        Assert.Null(value);
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Failure_PreservesErrorAndSkipsBothDelegates(bool taskReceiver)
    {
        var result = await Map<int, string?, int>(Result<int, string?>.Err(null), taskReceiver,
            _ => throw new InvalidOperationException("unexpected mapper"),
            _ => throw new InvalidOperationException("unexpected error mapper"));
        Assert.True(result.TryGetError(out var error));
        Assert.Null(error);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task MapperException_IsMapped(bool taskReceiver, bool faultedTask)
    {
        var exception = new FormatException("failed");
        Exception? observed = null;
        Task<int> Mapper(int _) => faultedTask ? Task.FromException<int>(exception) : throw exception;
        var result = await Map(Result<int, string>.Ok(1), taskReceiver, Mapper, ex => { observed = ex; return ex.Message; });
        Assert.True(result.TryGetError(out var error));
        Assert.Equal("failed", error);
        Assert.Same(exception, observed);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cancellation_PropagatesWithoutMapping(bool taskReceiver)
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var errorCalls = 0;
        string Convert(Exception _) { errorCalls++; return "mapped"; }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Map(Result<int, string>.Err("original"), taskReceiver, x => Task.FromResult(x), Convert, cts.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Map(Result<int, string>.Ok(1), taskReceiver, _ => Task.FromException<int>(new OperationCanceledException()), Convert));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Map<int, string, int>(Result<int, string>.Ok(1), taskReceiver, _ => throw new OperationCanceledException(), Convert));
        Assert.Equal(0, errorCalls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellationAfterMapping_Propagates(bool taskReceiver)
    {
        using var cts = new CancellationTokenSource();
        var resultTask = Map(Result<int, string>.Ok(1), taskReceiver, x => { cts.Cancel(); return Task.FromResult(x); },
            _ => throw new InvalidOperationException("unexpected"), cts.Token);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => resultTask);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NullArgumentsAndErrorMapperExceptions_Propagate(bool taskReceiver)
    {
        var failure = Result<int, string>.Err("original");
        var mapperException = await Assert.ThrowsAsync<ArgumentNullException>(() => Map<int, string, int>(failure, taskReceiver, null!, _ => "error"));
        Assert.Equal("asyncMapper", mapperException.ParamName);
        var errorMapperException = await Assert.ThrowsAsync<ArgumentNullException>(() => Map<int, string, int>(failure, taskReceiver, x => Task.FromResult(x), null!));
        Assert.Equal("exceptionToErrorMapper", errorMapperException.ParamName);
        var error = new FormatException("error mapper");
        var actual = await Assert.ThrowsAsync<FormatException>(() => Map<int, string, int>(Result<int, string>.Ok(1), taskReceiver,
            _ => Task.FromException<int>(new InvalidOperationException()), _ => throw error));
        Assert.Same(error, actual);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Map<int, string, int>(default, taskReceiver, x => Task.FromResult(x), _ => "mapped"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PendingMapper_IsAwaitedAndItsFaultIsMapped(bool taskReceiver)
    {
        var source = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = Map(Result<int, string>.Ok(1), taskReceiver, _ => source.Task, ex => ex.Message);
        Assert.False(pending.IsCompleted);
        source.SetException(new FormatException("later failure"));
        var result = await pending;
        Assert.True(result.TryGetError(out var error));
        Assert.Equal("later failure", error);
    }

    [Fact]
    public async Task TaskReceiver_AwaitsInputBeforeCheckingCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var input = new TaskCompletionSource<Result<int, string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = input.Task.TryMapAsync(x => Task.FromResult(x), _ => "mapped", cts.Token);
        Assert.False(pending.IsCompleted);
        input.SetResult(Result<int, string>.Ok(1));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    [Fact]
    public async Task TaskReceiver_PropagatesInputFaultAndValidatesNull()
    {
        var exception = new FormatException("input");
        var resultTask = Task.FromException<Result<int, string>>(exception);
        var actual = await Assert.ThrowsAsync<FormatException>(() => resultTask.TryMapAsync(x => Task.FromResult(x), _ => "mapped"));
        Assert.Same(exception, actual);
        Task<Result<int, string>> missing = null!;
        var argument = await Assert.ThrowsAsync<ArgumentNullException>(() => missing.TryMapAsync(x => Task.FromResult(x), _ => "mapped"));
        Assert.Equal("resultTask", argument.ParamName);
    }
}
