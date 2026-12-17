using System.Text.Json;
using Esox.SharpAndRusty.Extensions;
using Esox.SharpAndRusty.Types;

namespace Esox.SharpAndRusty.Tests.Extensions;

public class TryExtensionsTests
{
    [Fact]
    public void Try_WithSuccessfulFunction_ReturnsOk()
    {
        // Arrange & Act
        var result = TryExtensions.Try(() => 42);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var value));
        Assert.Equal(42, value);
    }

    [Fact]
    public void Try_WithThrowingFunction_ReturnsErr()
    {
        // Arrange & Act
        var result = TryExtensions.Try<int>(() => throw new InvalidOperationException("Test error"));

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetError(out var error));
        Assert.IsType<InvalidOperationException>(error);
        Assert.Equal("Test error", error.Message);
    }

    [Fact]
    public void Try_WithNullFunction_ThrowsArgumentNullException()
    {
        // Arrange, Act & Assert
        Assert.Throws<ArgumentNullException>(() =>
            TryExtensions.Try<int>(null!));
    }

    [Fact]
    public void Try_WithJsonDeserialization_Success()
    {
        // Arrange
        var json = """{"Name":"Alice","Age":30}""";

        // Act
        var result = TryExtensions.Try(() =>
            JsonSerializer.Deserialize<TestUser>(json));

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var user));
        Assert.NotNull(user);
        Assert.Equal("Alice", user.Name);
        Assert.Equal(30, user.Age);
    }

    [Fact]
    public void Try_WithJsonDeserialization_Failure()
    {
        // Arrange
        var json = "invalid json";

        // Act
        var result = TryExtensions.Try(() =>
            JsonSerializer.Deserialize<TestUser>(json));

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetError(out var error));
        Assert.IsType<JsonException>(error);
    }


    [Fact]
    public void Try_WithErrorMapper_Success_ReturnsOk()
    {
        // Arrange & Act
        var result = TryExtensions.Try(
            () => int.Parse("42"),
            ex => $"Parse failed: {ex.Message}");

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var value));
        Assert.Equal(42, value);
    }

    [Fact]
    public void Try_WithErrorMapper_Failure_ReturnsMappedError()
    {
        // Arrange & Act
        var result = TryExtensions.Try(
            () => int.Parse("invalid"),
            ex => $"Parse failed: {ex.Message}");

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetError(out var error));
        Assert.Contains("Parse failed:", error);
    }

    [Fact]
    public void Try_WithErrorMapper_NullFunction_ThrowsArgumentNullException()
    {
        // Arrange, Act & Assert
        Assert.Throws<ArgumentNullException>(() =>
            TryExtensions.Try<int, string>(null!, ex => ex.Message));
    }

    [Fact]
    public void Try_WithErrorMapper_NullMapper_ThrowsArgumentNullException()
    {
        // Arrange, Act & Assert
        Assert.Throws<ArgumentNullException>(() =>
            TryExtensions.Try(() => 42, (Func<Exception, string>)null!));
    }

    [Fact]
    public void Try_WithErrorMapper_CustomErrorType()
    {
        // Arrange
        Error ErrorMapper(Exception ex) =>
            Error.New(ex.Message)
                .WithKind(ErrorKind.InvalidInput);

        // Act
        var result = TryExtensions.Try(
            () => int.Parse("invalid"),
            (Func<Exception, Error>?)ErrorMapper);

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetError(out var error));
        Assert.Equal(ErrorKind.InvalidInput, error.Kind);
    }


    [Fact]
    public async Task TryAsync_WithSuccessfulFunction_ReturnsOk()
    {
        // Arrange & Act
        var result = await TryExtensions.TryAsync(async () =>
        {
            await Task.Delay(10);
            return 42;
        });

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var value));
        Assert.Equal(42, value);
    }

    [Fact]
    public async Task TryAsync_WithThrowingFunction_ReturnsErr()
    {
        // Arrange & Act
        var result = await TryExtensions.TryAsync<int>(async () =>
        {
            await Task.Delay(10);
            throw new InvalidOperationException("Async error");
        });

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetError(out var error));
        Assert.IsType<InvalidOperationException>(error);
        Assert.Equal("Async error", error.Message);
    }

    [Fact]
    public async Task TryAsync_WithNullFunction_ThrowsArgumentNullException()
    {
        // Arrange, Act & Assert
        await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await TryExtensions.TryAsync<int>(null!));
    }

    [Fact]
    public async Task TryAsync_WithCancellation_ThrowsOperationCanceledException()
    {
        // Arrange
        var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        // Act
        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await TryExtensions.TryAsync(async () =>
            {
                await Task.Delay(1000, cts.Token);
                return 42;
            }, cts.Token));
    }

    [Fact]
    public async Task TryAsync_WithErrorMapper_Cancelled_ThrowsAndDoesNotMap()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var mapped = false;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await TryExtensions.TryAsync(async () =>
            {
                await Task.Delay(1000, cts.Token);
                return 42;
            }, ex =>
            {
                mapped = true;
                return ex.Message;
            }, cts.Token));

        Assert.False(mapped);
    }

    [Fact]
    public async Task TryAsync_OperationThrowsCancellation_Rethrows()
    {
        await Assert.ThrowsAsync<TaskCanceledException>(async () =>
            await TryExtensions.TryAsync<int>(() => throw new TaskCanceledException()));
    }

    [Fact]
    public async Task TryAsync_WithFileRead_Success()
    {
        // Arrange
        var tempFile = Path.GetTempFileName();
        await File.WriteAllTextAsync(tempFile, "Hello World");

        try
        {
            // Act
            var result = await TryExtensions.TryAsync(async () =>
                await File.ReadAllTextAsync(tempFile));

            // Assert
            Assert.True(result.IsSuccess);
            Assert.True(result.TryGetValue(out var content));
            Assert.Equal("Hello World", content);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }


    [Fact]
    public async Task TryAsync_WithErrorMapper_Success_ReturnsOk()
    {
        // Arrange & Act
        var result = await TryExtensions.TryAsync(
            async () =>
            {
                await Task.Delay(10);
                return 42;
            },
            ex => $"Async error: {ex.Message}");

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var value));
        Assert.Equal(42, value);
    }

    [Fact]
    public async Task TryAsync_WithErrorMapper_Failure_ReturnsMappedError()
    {
        // Arrange & Act
        var result = await TryExtensions.TryAsync(
            async Task<int> () =>
            {
                await Task.Delay(10);
                throw new InvalidOperationException("Async failure");
            },
            ex => $"Error: {ex.Message}");

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetError(out var error));
        Assert.Contains("Error: Async failure", error);
    }

    [Fact]
    public async Task TryAsync_WithErrorMapper_NullFunction_ThrowsArgumentNullException()
    {
        // Arrange, Act & Assert
        await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await TryExtensions.TryAsync<int, string>(null!, ex => ex.Message));
    }

    [Fact]
    public async Task TryAsync_WithErrorMapper_NullMapper_ThrowsArgumentNullException()
    {
        // Arrange, Act & Assert
        await Assert.ThrowsAsync<ArgumentNullException>(async () =>
            await TryExtensions.TryAsync(
                async () =>
                {
                    await Task.Delay(10);
                    return 42;
                },
                (Func<Exception, string>)null!));
    }


    [Fact]
    public void TryOption_WithSuccessfulFunction_ReturnsSome()
    {
        // Arrange & Act
        var result = TryExtensions.TryOption(() => "Hello");

        // Assert
        Assert.True(result.IsSome());
        if (result is Option<string>.Some some)
        {
            Assert.Equal("Hello", some.Value);
        }
    }

    [Fact]
    public void TryOption_WithNullResult_ReturnsNone()
    {
        // Arrange & Act
        var result = TryExtensions.TryOption<string>(() => null);

        // Assert
        Assert.True(result.IsNone());
    }

    [Fact]
    public void TryOption_WithThrowingFunction_ReturnsNone()
    {
        // Arrange & Act
        var result = TryExtensions.TryOption<string>(() =>
            throw new InvalidOperationException("Error"));

        // Assert
        Assert.True(result.IsNone());
    }

    [Fact]
    public void TryOption_WithNullFunction_ThrowsArgumentNullException()
    {
        // Arrange, Act & Assert
        Assert.Throws<ArgumentNullException>(() =>
            TryExtensions.TryOption<string>(null!));
    }

    [Fact]
    public void TryOption_WithFirstOrDefault_Found()
    {
        // Arrange
        var users = new[] { new TestUser("Alice", 30), new TestUser("Bob", 25) };

        // Act
        var result = TryExtensions.TryOption(() =>
            users.FirstOrDefault(u => u.Name == "Alice"));

        // Assert
        Assert.True(result.IsSome());
        if (result is Option<TestUser>.Some some)
        {
            Assert.Equal("Alice", some.Value.Name);
        }
    }

    [Fact]
    public void TryOption_WithFirstOrDefault_NotFound()
    {
        // Arrange
        var users = new[] { new TestUser("Alice", 30), new TestUser("Bob", 25) };

        // Act
        var result = TryExtensions.TryOption(() =>
            users.FirstOrDefault(u => u.Name == "Charlie"));

        // Assert
        Assert.True(result.IsNone());
    }


    [Fact]
    public async Task TryOptionAsync_WithSuccessfulFunction_ReturnsSome()
    {
        // Arrange & Act
        var result = await TryExtensions.TryOptionAsync(async () =>
        {
            await Task.Delay(10);
            return "Hello";
        });

        // Assert
        Assert.True(result.IsSome());
        if (result is Option<string>.Some some)
        {
            Assert.Equal("Hello", some.Value);
        }
    }

    [Fact]
    public async Task TryOptionAsync_WithNullResult_ReturnsNone()
    {
        // Arrange & Act
        var result = await TryExtensions.TryOptionAsync<string>(async () =>
        {
            await Task.Delay(10);
            return null;
        });

        // Assert
        Assert.True(result.IsNone());
    }

    [Fact]
    public async Task TryOptionAsync_WithThrowingFunction_ReturnsNone()
    {
        // Arrange & Act
        var result = await TryExtensions.TryOptionAsync<string>(async () =>
        {
            await Task.Delay(10);
            throw new InvalidOperationException("Error");
        });

        // Assert
        Assert.True(result.IsNone());
    }

    [Fact]
    public async Task TryOptionAsync_WithNullFunction_ThrowsArgumentNullException()
    {
        var original = await Assert.ThrowsAsync<ArgumentNullException>(() =>
            TryExtensions.TryOptionAsync<string>(null!));
        var tokenAware = await Assert.ThrowsAsync<ArgumentNullException>(() =>
            TryExtensions.TryOptionAsync<string>((Func<CancellationToken, Task<string?>>)null!, default));
        Assert.Equal("asyncFunc", original.ParamName);
        Assert.Equal("asyncFunc", tokenAware.ParamName);
    }

    [Fact]
    public async Task TryOptionAsync_WithCancellation_ThrowsBeforeInvokingFunction()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var called = false;

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            TryExtensions.TryOptionAsync(() => { called = true; return Task.FromResult<string?>("Hello"); }, cts.Token));

        Assert.Equal(cts.Token, exception.CancellationToken);
        Assert.False(called);
    }

    [Fact]
    public async Task TryOptionAsync_WhenFunctionCancels_PropagatesCancellation()
    {
        var exception = new OperationCanceledException("operation canceled");
        var actual = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            TryExtensions.TryOptionAsync<string>(() => Task.FromException<string?>(exception)));
        var synchronous = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            TryExtensions.TryOptionAsync<string>(() => throw exception));
        Assert.Same(exception, actual);
        Assert.Same(exception, synchronous);
    }

    [Fact]
    public async Task TryOptionAsync_TokenAwareFunction_WithPreCanceledToken_IsNotInvoked()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var called = false;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            TryExtensions.TryOptionAsync<string>(_ => { called = true; return Task.FromResult<string?>("value"); }, cts.Token));
        Assert.False(called);
    }

    [Fact]
    public async Task TryOptionAsync_TokenAwareFunction_IgnoringCancellation_CanSucceed()
    {
        using var cts = new CancellationTokenSource();
        var result = await TryExtensions.TryOptionAsync<string>(_ =>
        {
            cts.Cancel();
            return Task.FromResult<string?>("value");
        }, cts.Token);
        Assert.Equal("value", Assert.IsType<Option<string>.Some>(result).Value);
    }

    [Fact]
    public async Task TryOptionAsync_TokenAwareFunction_ObservesCancellationInProgress()
    {
        using var cts = new CancellationTokenSource();
        var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = TryExtensions.TryOptionAsync<string>(async token =>
        {
            started.SetResult(token);
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return "unreachable";
        }, cts.Token);

        Assert.Equal(cts.Token, await started.Task);
        Assert.False(pending.IsCompleted);
        await cts.CancelAsync();
        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Equal(cts.Token, exception.CancellationToken);
    }

    [Fact]
    public async Task TryOptionAsync_TokenAwareFunction_HandlesValuesAndNonCancellationExceptions()
    {
        var some = await TryExtensions.TryOptionAsync<string>(_ => Task.FromResult<string?>("value"), default);
        var none = await TryExtensions.TryOptionAsync<string>(_ => Task.FromResult<string?>(null), default);
        var fault = await TryExtensions.TryOptionAsync<string>(_ => Task.FromException<string?>(new FormatException()), default);

        Assert.Equal("value", Assert.IsType<Option<string>.Some>(some).Value);
        Assert.IsType<Option<string>.None>(none);
        Assert.IsType<Option<string>.None>(fault);
    }


    [Fact]
    public void Integration_JsonParsingPipeline()
    {
        // Arrange
        var json = """{"Name":"Alice","Age":30}""";

        // Act
        var result = TryExtensions.Try(
                () => JsonSerializer.Deserialize<TestUser>(json),
                ex => $"Deserialization failed: {ex.Message}")
            .Bind(user => user != null
                ? Result<TestUser, string>.Ok(user)
                : Result<TestUser, string>.Err("User was null"))
            .Map(user => user.Name);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var name));
        Assert.Equal("Alice", name);
    }

    [Fact]
    public async Task Integration_AsyncDataProcessing()
    {
        // Arrange
        var tempFile = Path.GetTempFileName();
        await File.WriteAllTextAsync(tempFile, "42");

        try
        {
            // Act
            var result = await TryExtensions.TryAsync(
                async () => await File.ReadAllTextAsync(tempFile),
                ex => $"Read failed: {ex.Message}");

            var parsed = result.Bind(content =>
                TryExtensions.Try(
                    () => int.Parse(content),
                    ex => $"Parse failed: {ex.Message}"));

            // Assert
            Assert.True(parsed.IsSuccess);
            Assert.True(parsed.TryGetValue(out var value));
            Assert.Equal(42, value);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void Integration_OptionChaining()
    {
        // Arrange
        var users = new[]
        {
            new TestUser("Alice", 30),
            new TestUser("Bob", 25),
            new TestUser("Charlie", 35)
        };

        // Act
        var result = TryExtensions.TryOption(() =>
                users.FirstOrDefault(u => u.Name == "Bob"))
            .Filter(u => u.Age >= 18)
            .Map(u => $"{u.Name} is {u.Age} years old");

        // Assert
        Assert.True(result.IsSome());
        if (result is Option<string>.Some some)
        {
            Assert.Equal("Bob is 25 years old", some.Value);
        }
    }


    private record TestUser(string Name, int Age);
}