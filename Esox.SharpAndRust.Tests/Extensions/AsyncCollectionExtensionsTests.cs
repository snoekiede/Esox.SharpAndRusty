using Esox.SharpAndRusty.Extensions;
using Esox.SharpAndRusty.Types;

namespace Esox.SharpAndRusty.Tests.Extensions;

public class AsyncCollectionExtensionsTests
{
    [Fact]
    public async Task CollectionOperations_NullReceivers_ThrowArgumentNullException()
    {
        IEnumerable<Task<Option<int>>> optionTasks = null!;
        IEnumerable<Task<Result<int, string>>> resultTasks = null!;
        IEnumerable<int> source = null!;

        Assert.Equal("taskEnumerable", (await Assert.ThrowsAsync<ArgumentNullException>(() => optionTasks.SequenceAsync())).ParamName);
        Assert.Equal("taskEnumerable", (await Assert.ThrowsAsync<ArgumentNullException>(() => optionTasks.CollectSomeAsync())).ParamName);
        Assert.Equal("resultTasks", (await Assert.ThrowsAsync<ArgumentNullException>(() => resultTasks.SequenceAsync())).ParamName);
        Assert.Equal("resultTasks", (await Assert.ThrowsAsync<ArgumentNullException>(() => resultTasks.CollectOkAsync())).ParamName);
        Assert.Equal("resultTasks", (await Assert.ThrowsAsync<ArgumentNullException>(() => resultTasks.CollectErrAsync())).ParamName);
        Assert.Equal("resultTasks", (await Assert.ThrowsAsync<ArgumentNullException>(() => resultTasks.PartitionResultsAsync())).ParamName);
        Assert.Equal("source", (await Assert.ThrowsAsync<ArgumentNullException>(() => source.TraverseAsync<int, int>(_ => Task.FromResult<Option<int>>(new Option<int>.Some(1))))).ParamName);
        Assert.Equal("source", (await Assert.ThrowsAsync<ArgumentNullException>(() => source.TraverseParallelAsync<int, int>(_ => Task.FromResult<Option<int>>(new Option<int>.Some(1))))).ParamName);
        Assert.Equal("source", (await Assert.ThrowsAsync<ArgumentNullException>(() => source.TraverseAsync<int, int, string>(_ => Task.FromResult(Result<int, string>.Ok(1))))).ParamName);
        Assert.Equal("source", (await Assert.ThrowsAsync<ArgumentNullException>(() => source.TraverseParallelAsync<int, int, string>(_ => Task.FromResult(Result<int, string>.Ok(1))))).ParamName);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TraverseOperations_NullSelector_ThrowsForEmptyAndNonEmptySources(bool empty)
    {
        var source = empty ? Array.Empty<int>() : new[] { 1 };
        Func<int, Task<Option<int>>> optionSelector = null!;
        Func<int, Task<Result<int, string>>> resultSelector = null!;

        Assert.Equal("asyncSelector", (await Assert.ThrowsAsync<ArgumentNullException>(() => source.TraverseAsync(optionSelector))).ParamName);
        Assert.Equal("asyncSelector", (await Assert.ThrowsAsync<ArgumentNullException>(() => source.TraverseParallelAsync(optionSelector))).ParamName);
        Assert.Equal("asyncSelector", (await Assert.ThrowsAsync<ArgumentNullException>(() => source.TraverseAsync(resultSelector))).ParamName);
        Assert.Equal("asyncSelector", (await Assert.ThrowsAsync<ArgumentNullException>(() => source.TraverseParallelAsync(resultSelector))).ParamName);
    }

    [Fact]
    public async Task TraverseOperations_EmptySource_ReturnsEmptySuccessWithoutCallingSelector()
    {
        var source = Array.Empty<int>();
        Task<Option<int>> OptionSelector(int _) => throw new InvalidOperationException("Selector must not run.");
        Task<Result<int, string>> ResultSelector(int _) => throw new InvalidOperationException("Selector must not run.");

        var option = Assert.IsType<Option<IEnumerable<int>>.Some>(await source.TraverseAsync(OptionSelector));
        var parallelOption = Assert.IsType<Option<IEnumerable<int>>.Some>(await source.TraverseParallelAsync(OptionSelector));
        var result = await source.TraverseAsync(ResultSelector);
        var parallelResult = await source.TraverseParallelAsync(ResultSelector);

        Assert.Empty(option.Value);
        Assert.Empty(parallelOption.Value);
        Assert.True(result.TryGetValue(out var values));
        Assert.Empty(values);
        Assert.True(parallelResult.TryGetValue(out var parallelValues));
        Assert.Empty(parallelValues);
    }

    [Fact]
    public async Task SequenceAsync_Option_AllSome_ReturnsSomeWithAllValues()
    {
        // Arrange
        var tasks = new[]
        {
            Task.FromResult<Option<int>>(new Option<int>.Some(1)),
            Task.FromResult<Option<int>>(new Option<int>.Some(2)),
            Task.FromResult<Option<int>>(new Option<int>.Some(3))
        };

        // Act
        var result = await tasks.SequenceAsync();

        // Assert
        Assert.True(result.IsSome());
        if (result is Option<IEnumerable<int>>.Some some)
        {
            Assert.Equal([1, 2, 3], some.Value);
        }
    }

    [Fact]
    public async Task SequenceAsync_Option_WithNone_ReturnsNone()
    {
        // Arrange
        var tasks = new[]
        {
            Task.FromResult<Option<int>>(new Option<int>.Some(1)),
            Task.FromResult<Option<int>>(new Option<int>.None()),
            Task.FromResult<Option<int>>(new Option<int>.Some(3))
        };

        // Act
        var result = await tasks.SequenceAsync();

        // Assert
        Assert.True(result.IsNone());
    }

    [Fact]
    public async Task SequenceAsync_Option_WithCancellation_ThrowsOperationCanceledException()
    {
        // Arrange
        var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var tasks = new[]
        {
            Task.FromResult<Option<int>>(new Option<int>.Some(1)),
            Task.FromResult<Option<int>>(new Option<int>.Some(2))
        };

        // Act & Assert
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await tasks.SequenceAsync(cts.Token));
    }


    [Fact]
    public async Task TraverseAsync_Option_AllSucceed_ReturnsSomeWithAllValues()
    {
        // Arrange
        var numbers = new[] { 1, 2, 3 };

        // Act
        var result = await numbers.TraverseAsync<int, int>(async n =>
        {
            await Task.Delay(10);
            return new Option<int>.Some(n * 2);
        });

        // Assert
        Assert.True(result.IsSome());
        if (result is Option<IEnumerable<int>>.Some some)
        {
            Assert.Equal([2, 4, 6], some.Value);
        }
    }

    [Fact]
    public async Task TraverseAsync_Option_WithFailure_ReturnsNone()
    {
        // Arrange
        var numbers = new[] { 1, 2, 3, 4, 5 };

        // Act
        var result = await numbers.TraverseAsync<int, int>(async n =>
        {
            await Task.Delay(10);
            return n == 3
                ? new Option<int>.None()
                : new Option<int>.Some(n);
        });

        // Assert
        Assert.True(result.IsNone());
    }

    [Fact]
    public async Task TraverseAsync_Option_ShortCircuits_OnFirstNone()
    {
        // Arrange
        var numbers = new[] { 1, 2, 3, 4, 5 };
        var callCount = 0;

        // Act
        var result = await numbers.TraverseAsync<int, int>(async n =>
        {
            Interlocked.Increment(ref callCount);
            await Task.Delay(10);
            return n == 3
                ? new Option<int>.None()
                : new Option<int>.Some(n);
        });

        // Assert
        Assert.True(result.IsNone());
        Assert.Equal(3, callCount); // Should stop at 3
    }


    [Fact]
    public async Task TraverseParallelAsync_Option_AllSucceed_ReturnsSomeWithAllValues()
    {
        // Arrange
        var numbers = Enumerable.Range(1, 10).ToArray();

        // Act
        var result = await numbers.TraverseParallelAsync<int, int>(
            async n =>
            {
                await Task.Delay(10);
                return new Option<int>.Some(n * 2);
            },
            5);

        // Assert
        Assert.True(result.IsSome());
        if (result is Option<IEnumerable<int>>.Some some)
        {
            Assert.Equal(numbers.Select(n => n * 2), some.Value);
        }
    }

    [Fact]
    public async Task TraverseParallelAsync_Option_WithFailure_ReturnsNone()
    {
        // Arrange
        var numbers = Enumerable.Range(1, 10).ToArray();

        // Act
        var result = await numbers.TraverseParallelAsync<int, int>(
            async n =>
            {
                await Task.Delay(10);
                return n == 5
                    ? new Option<int>.None()
                    : new Option<int>.Some(n);
            },
            5);

        // Assert
        Assert.True(result.IsNone());
    }

    [Fact]
    public async Task TraverseParallelAsync_Option_PreservesOrder()
    {
        // Arrange
        var numbers = Enumerable.Range(1, 20).ToArray();

        // Act
        var result = await numbers.TraverseParallelAsync<int, int>(
            async n =>
            {
                // Add random delay to ensure order is maintained
                await Task.Delay(Random.Shared.Next(1, 20));
                return new Option<int>.Some(n);
            },
            10);

        // Assert
        Assert.True(result.IsSome());
        if (result is Option<IEnumerable<int>>.Some some)
        {
            Assert.Equal(numbers, some.Value);
        }
    }


    [Fact]
    public async Task CollectSomeAsync_MixedOptions_ReturnsOnlySomeValues()
    {
        // Arrange
        var tasks = new[]
        {
            Task.FromResult<Option<int>>(new Option<int>.Some(1)),
            Task.FromResult<Option<int>>(new Option<int>.None()),
            Task.FromResult<Option<int>>(new Option<int>.Some(3)),
            Task.FromResult<Option<int>>(new Option<int>.None()),
            Task.FromResult<Option<int>>(new Option<int>.Some(5))
        };

        // Act
        var result = await tasks.CollectSomeAsync();

        // Assert
        Assert.Equal([1, 3, 5], result);
    }

    [Fact]
    public async Task CollectSomeAsync_AllNone_ReturnsEmptyCollection()
    {
        // Arrange
        var tasks = new[]
        {
            Task.FromResult<Option<int>>(new Option<int>.None()),
            Task.FromResult<Option<int>>(new Option<int>.None())
        };

        // Act
        var result = await tasks.CollectSomeAsync();

        // Assert
        Assert.Empty(result);
    }


    [Fact]
    public async Task SequenceAsync_Result_AllOk_ReturnsOkWithAllValues()
    {
        // Arrange
        var tasks = new[]
        {
            Task.FromResult(Result<int, string>.Ok(1)),
            Task.FromResult(Result<int, string>.Ok(2)),
            Task.FromResult(Result<int, string>.Ok(3))
        };

        // Act
        var result = await tasks.SequenceAsync();

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var values));
        Assert.Equal([1, 2, 3], values);
    }

    [Fact]
    public async Task SequenceAsync_Result_WithError_ReturnsFirstError()
    {
        // Arrange
        var tasks = new[]
        {
            Task.FromResult(Result<int, string>.Ok(1)),
            Task.FromResult(Result<int, string>.Err("error1")),
            Task.FromResult(Result<int, string>.Err("error2"))
        };

        // Act
        var result = await tasks.SequenceAsync();

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetError(out var error));
        Assert.Equal("error1", error);
    }


    [Fact]
    public async Task TraverseAsync_Result_AllSucceed_ReturnsOkWithAllValues()
    {
        // Arrange
        var strings = new[] { "1", "2", "3" };

        // Act
        var result = await strings.TraverseAsync<string, int, string>(async s =>
        {
            await Task.Delay(10);
            return int.TryParse(s, out var n)
                ? Result<int, string>.Ok(n)
                : Result<int, string>.Err($"Invalid: {s}");
        });

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var values));
        Assert.Equal([1, 2, 3], values);
    }

    [Fact]
    public async Task TraverseAsync_Result_WithFailure_ReturnsFirstError()
    {
        // Arrange
        var strings = new[] { "1", "invalid", "3" };

        // Act
        var result = await strings.TraverseAsync<string, int, string>(async s =>
        {
            await Task.Delay(10);
            return int.TryParse(s, out var n)
                ? Result<int, string>.Ok(n)
                : Result<int, string>.Err($"Invalid: {s}");
        });

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetError(out var error));
        Assert.Equal("Invalid: invalid", error);
    }

    [Fact]
    public async Task TraverseAsync_Result_WithNullError_PreservesNull()
    {
        var result = await new[] { 1, 2 }.TraverseAsync<int, int, string?>(
            _ => Task.FromResult(Result<int, string?>.Err(null)));

        Assert.True(result.TryGetError(out var error));
        Assert.Null(error);
    }

    [Fact]
    public async Task TraverseAsync_Result_ShortCircuits_OnFirstError()
    {
        // Arrange
        var numbers = new[] { 1, 2, 3, 4, 5 };
        var callCount = 0;

        // Act
        var result = await numbers.TraverseAsync<int, int, string>(async n =>
        {
            Interlocked.Increment(ref callCount);
            await Task.Delay(10);
            return n == 3
                ? Result<int, string>.Err("error at 3")
                : Result<int, string>.Ok(n);
        });

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(3, callCount); // Should stop at 3
    }


    [Fact]
    public async Task TraverseParallelAsync_Result_AllSucceed_ReturnsOkWithAllValues()
    {
        // Arrange
        var numbers = Enumerable.Range(1, 10).ToArray();

        // Act
        var result = await numbers.TraverseParallelAsync<int, int, string>(
            async n =>
            {
                await Task.Delay(10);
                return Result<int, string>.Ok(n * 2);
            },
            5);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var values));
        Assert.Equal(numbers.Select(n => n * 2), values);
    }

    [Fact]
    public async Task TraverseParallelAsync_Result_WithFailure_ReturnsError()
    {
        // Arrange
        var numbers = Enumerable.Range(1, 10).ToArray();

        // Act
        var result = await numbers.TraverseParallelAsync<int, int, string>(
            async n =>
            {
                await Task.Delay(10);
                return n == 5
                    ? Result<int, string>.Err("error at 5")
                    : Result<int, string>.Ok(n);
            },
            5);

        // Assert
        Assert.True(result.IsFailure);
    }


    [Fact]
    public async Task ResultOperations_PreserveOriginalErrorAndFirstInputOrder()
    {
        var first = new object();
        var second = new object();
        var tasks = new[]
        {
            Task.FromResult(Result<int, object>.Ok(1)),
            Task.FromResult(Result<int, object>.Err(first)),
            Task.FromResult(Result<int, object>.Err(second))
        };

        var sequence = await tasks.SequenceAsync();
        var traverse = await new[] { 0, 1, 2 }.TraverseAsync<int, int, object>(i => tasks[i]);
        var parallel = await new[] { 0, 1, 2 }.TraverseParallelAsync<int, int, object>(i => tasks[i]);

        Assert.True(sequence.TryGetError(out var sequenceError));
        Assert.Same(first, sequenceError);
        Assert.True(traverse.TryGetError(out var traverseError));
        Assert.Same(first, traverseError);
        Assert.True(parallel.TryGetError(out var parallelError));
        Assert.Same(first, parallelError);
    }

    [Fact]
    public async Task ResultOperations_PreserveNullErrors()
    {
        var tasks = new[] { Task.FromResult(Result<int, string?>.Err(null)) };

        var sequence = await tasks.SequenceAsync();
        var parallel = await new[] { 1 }.TraverseParallelAsync<int, int, string?>(_ => tasks[0]);

        Assert.True(sequence.TryGetError(out var sequenceError));
        Assert.Null(sequenceError);
        Assert.True(parallel.TryGetError(out var parallelError));
        Assert.Null(parallelError);
    }

    [Fact]
    public async Task ResultOperations_WithCancellation_PropagateCancellation()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var tasks = new[] { Task.FromResult(Result<int, string>.Ok(1)) };
        var numbers = new[] { 1 };

        await Assert.ThrowsAsync<OperationCanceledException>(() => tasks.SequenceAsync(cts.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => numbers.TraverseAsync<int, int, string>(_ => tasks[0], cts.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => numbers.TraverseParallelAsync<int, int, string>(_ => tasks[0], cancellationToken: cts.Token));
    }

    [Fact]
    public async Task CollectOkAsync_MixedResults_ReturnsOnlyOkValues()
    {
        // Arrange
        var tasks = new[]
        {
            Task.FromResult(Result<int, string>.Ok(1)),
            Task.FromResult(Result<int, string>.Err("error1")),
            Task.FromResult(Result<int, string>.Ok(3)),
            Task.FromResult(Result<int, string>.Err("error2")),
            Task.FromResult(Result<int, string>.Ok(5))
        };

        // Act
        var result = await tasks.CollectOkAsync();

        // Assert
        Assert.Equal([1, 3, 5], result);
    }

    [Fact]
    public async Task CollectOkAsync_AllErr_ReturnsEmptyCollection()
    {
        // Arrange
        var tasks = new[]
        {
            Task.FromResult(Result<int, string>.Err("error1")),
            Task.FromResult(Result<int, string>.Err("error2"))
        };

        // Act
        var result = await tasks.CollectOkAsync();

        // Assert
        Assert.Empty(result);
    }


    [Fact]
    public async Task CollectErrAsync_MixedResults_ReturnsOnlyErrors()
    {
        // Arrange
        var tasks = new[]
        {
            Task.FromResult(Result<int, string>.Ok(1)),
            Task.FromResult(Result<int, string>.Err("error1")),
            Task.FromResult(Result<int, string>.Ok(3)),
            Task.FromResult(Result<int, string>.Err("error2"))
        };

        // Act
        var result = await tasks.CollectErrAsync();

        // Assert
        Assert.Equal(["error1", "error2"], result);
    }

    [Fact]
    public async Task CollectErrAsync_AllOk_ReturnsEmptyCollection()
    {
        // Arrange
        var tasks = new[]
        {
            Task.FromResult(Result<int, string>.Ok(1)),
            Task.FromResult(Result<int, string>.Ok(2))
        };

        // Act
        var result = await tasks.CollectErrAsync();

        // Assert
        Assert.Empty(result);
    }


    [Fact]
    public async Task PartitionResultsAsync_MixedResults_PartitionsCorrectly()
    {
        // Arrange
        var tasks = new[]
        {
            Task.FromResult(Result<int, string>.Ok(1)),
            Task.FromResult(Result<int, string>.Err("error1")),
            Task.FromResult(Result<int, string>.Ok(3)),
            Task.FromResult(Result<int, string>.Err("error2")),
            Task.FromResult(Result<int, string>.Ok(5))
        };

        // Act
        (var successes, var failures) = await tasks.PartitionResultsAsync();

        // Assert
        Assert.Equal(new[] { 1, 3, 5 }, successes);
        Assert.Equal(new[] { "error1", "error2" }, failures);
    }

    [Fact]
    public async Task PartitionResultsAsync_AllOk_ReturnsAllSuccessesNoFailures()
    {
        // Arrange
        var tasks = new[]
        {
            Task.FromResult(Result<int, string>.Ok(1)),
            Task.FromResult(Result<int, string>.Ok(2)),
            Task.FromResult(Result<int, string>.Ok(3))
        };

        // Act
        (var successes, var failures) = await tasks.PartitionResultsAsync();

        // Assert
        Assert.Equal(new[] { 1, 2, 3 }, successes);
        Assert.Empty(failures);
    }


    [Fact]
    public async Task Integration_Option_AsyncUserLookup_WorksCorrectly()
    {
        // Arrange
        var userIds = new[] { 1, 2, 3, 4, 5 };

        async Task<Option<string>> GetUserAsync(int id)
        {
            await Task.Delay(10);
            return id != 3
                ? new Option<string>.Some($"User{id}")
                : new Option<string>.None();
        }

        // Act
        var result = await userIds.TraverseAsync(GetUserAsync);

        // Assert - Should fail because user 3 doesn't exist
        Assert.True(result.IsNone());
    }

    [Fact]
    public async Task Integration_Result_AsyncBatchProcessing_WorksCorrectly()
    {
        // Arrange
        var items = Enumerable.Range(1, 20).ToArray();

        async Task<Result<int, string>> ProcessAsync(int item)
        {
            await Task.Delay(Random.Shared.Next(1, 20));
            return item % 10 == 0
                ? Result<int, string>.Err($"Cannot process {item}")
                : Result<int, string>.Ok(item * 2);
        }

        // Act
        var result = await items.TraverseParallelAsync(
            ProcessAsync,
            5);

        // Assert - Should fail on 10 or 20
        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task Integration_Result_BestEffortProcessing_CollectsSuccesses()
    {
        // Arrange
        var items = Enumerable.Range(1, 10).ToArray();

        async Task<Result<int, string>> ProcessAsync(int item)
        {
            await Task.Delay(10);
            return item % 3 == 0
                ? Result<int, string>.Err($"Error at {item}")
                : Result<int, string>.Ok(item * 2);
        }

        // Act
        var tasks = items.Select(ProcessAsync);
        (var successes, var failures) = await tasks.PartitionResultsAsync();

        // Assert
        Assert.Equal(7, successes.Count); // 1,2,4,5,7,8,10 succeed
        Assert.Equal(3, failures.Count); // 3,6,9 fail
    }

    [Fact]
    public async Task Integration_Option_ParallelApiCalls_WorksCorrectly()
    {
        // Arrange
        var urls = Enumerable.Range(1, 50).Select(i => $"https://api.example.com/item/{i}").ToArray();

        async Task<Option<string>> FetchAsync(string url)
        {
            await Task.Delay(Random.Shared.Next(5, 20));
            // Simulate some failures
            return url.Contains("25") || url.Contains("40")
                ? new Option<string>.None()
                : new Option<string>.Some($"Data from {url}");
        }

        // Act
        var result = await urls.TraverseParallelAsync(
            FetchAsync,
            10);

        // Assert - Should fail because some URLs return None
        Assert.True(result.IsNone());

        // Act - Best effort collection
        var tasks = urls.Select(FetchAsync);
        var available = await tasks.CollectSomeAsync();

        // Assert - Should get partial results
        Assert.Equal(48, available.Count()); // 50 - 2 failures
    }
}