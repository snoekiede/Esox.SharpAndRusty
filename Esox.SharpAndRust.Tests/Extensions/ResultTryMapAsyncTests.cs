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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TokenAwareMapper_ReceivesTokenAndCancelsInProgress(bool taskReceiver)
    {
        using var cts = new CancellationTokenSource();
        var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var errorCalls = 0;
        async Task<int> Mapper(int value, CancellationToken token)
        {
            started.SetResult(token);
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return value;
        }
        string Convert(Exception _) { errorCalls++; return "mapped"; }
        var input = Result<int, string>.Ok(42);
        var pending = taskReceiver
            ? Task.FromResult(input).TryMapAsync(Mapper, Convert, cts.Token)
            : input.TryMapAsync(Mapper, Convert, cts.Token);

        Assert.Equal(cts.Token, await started.Task);
        Assert.False(pending.IsCompleted);
        await cts.CancelAsync();
        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Equal(cts.Token, exception.CancellationToken);
        Assert.Equal(0, errorCalls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TokenAwareMapper_PreservesExistingMappingBehavior(bool taskReceiver)
    {
        using var cts = new CancellationTokenSource();
        Task<Result<int, string>> MapToken(Result<int, string> input, Func<int, CancellationToken, Task<int>> mapper) =>
            taskReceiver ? Task.FromResult(input).TryMapAsync(mapper, ex => ex.Message, cts.Token)
                         : input.TryMapAsync(mapper, ex => ex.Message, cts.Token);
        var success = await MapToken(Result<int, string>.Ok(21), (value, token) =>
        {
            Assert.Equal(cts.Token, token);
            return Task.FromResult(value * 2);
        });
        var failure = await MapToken(Result<int, string>.Err("original"), (_, _) => throw new InvalidOperationException("unexpected"));
        var fault = await MapToken(Result<int, string>.Ok(1), (_, _) => throw new FormatException("mapper failed"));
        Assert.True(success.TryGetValue(out var value));
        Assert.Equal(42, value);
        Assert.True(failure.TryGetError(out var error));
        Assert.Equal("original", error);
        Assert.True(fault.TryGetError(out var mappedError));
        Assert.Equal("mapper failed", mappedError);
        await Assert.ThrowsAsync<InvalidOperationException>(() => MapToken(default, (value, _) => Task.FromResult(value)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TokenAwareMapper_ValidatesArgumentsAndPreCancellation(bool taskReceiver)
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var input = Result<int, string>.Ok(1);
        var called = false;
        Task<int> Mapper(int value, CancellationToken _) { called = true; return Task.FromResult(value); }
        Task<Result<int, string>> MapToken(Func<int, CancellationToken, Task<int>> mapper, Func<Exception, string> errorMapper) =>
            taskReceiver ? Task.FromResult(input).TryMapAsync(mapper, errorMapper, cts.Token)
                         : input.TryMapAsync(mapper, errorMapper, cts.Token);

        var nullMapper = await Assert.ThrowsAsync<ArgumentNullException>(() => MapToken(null!, _ => "error"));
        var nullErrorMapper = await Assert.ThrowsAsync<ArgumentNullException>(() => MapToken(Mapper, null!));
        Assert.Equal("asyncMapper", nullMapper.ParamName);
        Assert.Equal("exceptionToErrorMapper", nullErrorMapper.ParamName);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => MapToken(Mapper, _ => "error"));
        Assert.False(called);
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
