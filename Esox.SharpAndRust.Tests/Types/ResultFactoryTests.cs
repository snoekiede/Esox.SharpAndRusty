using Esox.SharpAndRusty.Types;

namespace Esox.SharpAndRusty.Tests.Types;

public class ResultFactoryTests
{
    [Fact]
    public void Ok_ProvidesUnitWithDefaultOrCustomErrorType()
    {
        Result<Unit, Error> defaultResult = Result.Ok();
        Result<Unit, string> customResult = Result.Ok<string>();

        Assert.True(defaultResult.IsSuccess);
        Assert.Equal(Unit.Value, defaultResult.UnwrapOr(default));
        Assert.True(customResult.IsSuccess);
        Assert.Equal(Unit.Value, customResult.UnwrapOr(default));
    }

    [Fact]
    public void Try_CapturesValueAndOriginalException()
    {
        var expected = new InvalidOperationException("failed");
        Result<int, Exception> success = Result.Try(() => 42);
        Result<int, Exception> failure = Result.Try<int>(() => throw expected);

        Assert.True(success.IsSuccess);
        Assert.Equal(42, success.UnwrapOr(0));
        Assert.True(failure.TryGetError(out var error));
        Assert.Same(expected, error);
    }

    [Fact]
    public void Try_MapsExceptionsAndSupportsRichErrors()
    {
        var exception = new InvalidOperationException("failed");
        var calls = 0;
        string Map(Exception ex) { calls++; return ex.Message; }
        var success = Result.Try(() => 7, Map);
        var failure = Result.Try<int, string>(() => throw exception, Map);
        var rich = Result.Try<int, Error>(() => throw exception, Error.FromException);

        Assert.Equal(7, success.UnwrapOr(0));
        Assert.True(failure.TryGetError(out var error));
        Assert.Equal("failed", error);
        Assert.Equal(1, calls);
        Assert.True(rich.TryGetError(out var richError));
        Assert.Equal("failed", richError.Message);
    }

    [Fact]
    public void Try_ValidatesArgumentsAndPropagatesMapperFailures()
    {
        Assert.Equal("func", Assert.Throws<ArgumentNullException>(() => Result.Try<int>(null!)).ParamName);
        Assert.Equal("errorMapper", Assert.Throws<ArgumentNullException>(() => Result.Try<int, string>(() => 1, null!)).ParamName);
        var expected = new InvalidOperationException("mapper failed");
        Assert.Same(expected, Assert.Throws<InvalidOperationException>(() =>
            Result.Try<int, string>(() => throw new Exception(), _ => throw expected)));
    }

    [Fact]
    public async Task TryAsync_CapturesValuesAndMapsFailures()
    {
        var expected = new InvalidOperationException("failed");
        var success = await Result.TryAsync(() => Task.FromResult(42));
        var failure = await Result.TryAsync(() => Task.FromException<int>(expected));
        var mapped = await Result.TryAsync(() => Task.FromException<int>(expected), Error.FromException);

        Assert.Equal(42, success.UnwrapOr(0));
        Assert.True(failure.TryGetError(out var error));
        Assert.Same(expected, error);
        Assert.True(mapped.TryGetError(out var richError));
        Assert.Equal("failed", richError.Message);
    }

    [Fact]
    public async Task TryAsync_ValidatesArgumentsAndPropagatesMapperFailures()
    {
        var nullOperation = await Assert.ThrowsAsync<ArgumentNullException>(() => Result.TryAsync<int>(null!));
        var nullMapper = await Assert.ThrowsAsync<ArgumentNullException>(() => Result.TryAsync<int, string>(() => Task.FromResult(1), null!));
        var expected = new InvalidOperationException("mapper failed");
        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Result.TryAsync<int, string>(() => Task.FromException<int>(new Exception()), _ => throw expected));

        Assert.Equal("asyncFunc", nullOperation.ParamName);
        Assert.Equal("errorMapper", nullMapper.ParamName);
        Assert.Same(expected, actual);
    }

    [Fact]
    public async Task TryAsync_PropagatesCancellationWithoutRunningFunctionOrMapper()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var called = false;
        Task<int> Operation() { called = true; return Task.FromResult(1); }
        string Map(Exception _) { called = true; return "error"; }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Result.TryAsync(Operation, cts.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Result.TryAsync(Operation, Map, cts.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Result.TryAsync(() => Task.FromException<int>(new OperationCanceledException()), Map));
        Assert.False(called);
    }

    [Fact]
    public async Task TryAsync_DoesNotCancelAlreadyStartedOperation()
    {
        using var cts = new CancellationTokenSource();
        var completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var resultTask = Result.TryAsync(() => completion.Task, cts.Token);
        cts.Cancel();
        completion.SetResult(42);

        var result = await resultTask;
        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.UnwrapOr(0));
    }
}
