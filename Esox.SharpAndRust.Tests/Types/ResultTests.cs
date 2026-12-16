using Esox.SharpAndRusty.Types;

namespace Esox.SharpAndRusty.Tests.Types;

public class ResultTests
{
    [Fact]
    public void Ok_CreatesSuccessfulResult()
    {
        // Arrange & Act
        var result = Result<int, string>.Ok(42);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
    }

    [Fact]
    public void Err_CreatesFailedResult()
    {
        // Arrange & Act
        var result = Result<int, string>.Err("Error occurred");

        // Assert
        Assert.False(result.IsSuccess);
        Assert.True(result.IsFailure);
    }

    [Fact]
    public void Ok_WithNullValue_CreatesSuccessfulResult()
    {
        // Arrange & Act
        var result = Result<string?, int>.Ok(null);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
    }

    [Fact]
    public void Err_WithNullError_CreatesFailedResult()
    {
        // Arrange & Act
        var result = Result<int, string?>.Err(null);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.True(result.IsFailure);
    }

    [Fact]
    public void Match_ExecutesSuccessFunctionForSuccessfulResult()
    {
        // Arrange
        var result = Result<int, string>.Ok(42);
        var expectedValue = 84;

        // Act
        var actualValue = result.Match(
            value => value * 2,
            _ => 0
        );

        // Assert
        Assert.Equal(expectedValue, actualValue);
    }

    [Fact]
    public void Match_ExecutesFailureFunctionForFailedResult()
    {
        // Arrange
        var result = Result<int, string>.Err("Error occurred");
        var expectedMessage = "Error: Error occurred";

        // Act
        var actualMessage = result.Match(
            _ => "Success",
            error => $"Error: {error}"
        );

        // Assert
        Assert.Equal(expectedMessage, actualMessage);
    }

    [Fact]
    public void Match_ReturnsCorrectSuccessValue()
    {
        // Arrange
        var result = Result<string, int>.Ok("Hello");

        // Act
        var value = result.Match(
            v => v,
            _ => "Error"
        );

        // Assert
        Assert.Equal("Hello", value);
    }

    [Fact]
    public void Match_ReturnsCorrectErrorValue()
    {
        // Arrange
        var result = Result<string, int>.Err(404);

        // Act
        var errorCode = result.Match(
            _ => 0,
            e => e
        );

        // Assert
        Assert.Equal(404, errorCode);
    }

    [Fact]
    public void Match_WithComplexTypes_WorksCorrectly()
    {
        // Arrange
        var person = new Person { Name = "John", Age = 30 };
        var result = Result<Person, string>.Ok(person);

        // Act
        var name = result.Match(
            p => p.Name,
            _ => "Unknown"
        );

        var age = result.Match(
            p => p.Age.ToString(),
            _ => "Unknown"
        );

        // Assert
        Assert.Equal("John", name);
        Assert.Equal("30", age);
    }

    [Fact]
    public void IsFailure_IsOppositeOfIsSuccess_ForSuccessfulResult()
    {
        // Arrange
        var result = Result<int, string>.Ok(42);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
        Assert.Equal(!result.IsSuccess, result.IsFailure);
    }

    [Fact]
    public void IsFailure_IsOppositeOfIsSuccess_ForFailedResult()
    {
        // Arrange
        var result = Result<int, string>.Err("Error");

        // Assert
        Assert.False(result.IsSuccess);
        Assert.True(result.IsFailure);
        Assert.Equal(!result.IsSuccess, result.IsFailure);
    }

    [Fact]
    public void Match_CanReturnDifferentType_FromSuccessAndFailure()
    {
        // Arrange
        var successResult = Result<int, string>.Ok(42);
        var failureResult = Result<int, string>.Err("Error");

        // Act
        var successOutput = successResult.Match(
            value => $"Value: {value}",
            error => $"Error: {error}"
        );

        var failureOutput = failureResult.Match(
            value => $"Value: {value}",
            error => $"Error: {error}"
        );

        // Assert
        Assert.Equal("Value: 42", successOutput);
        Assert.Equal("Error: Error", failureOutput);
    }

    [Fact]
    public void TryGetValue_ReturnsValueForSuccessfulResult()
    {
        // Arrange
        var result = Result<int, string>.Ok(42);

        // Act
        var success = result.TryGetValue(out var value);

        // Assert
        Assert.True(success);
        Assert.Equal(42, value);
    }

    [Fact]
    public void TryGetValue_ReturnsFalseForFailedResult()
    {
        // Arrange
        var result = Result<int, string>.Err("Error");

        // Act
        var success = result.TryGetValue(out var value);

        // Assert
        Assert.False(success);
        Assert.Equal(0, value);
    }

    [Fact]
    public void TryGetError_ReturnsErrorForFailedResult()
    {
        // Arrange
        var result = Result<int, string>.Err("Error occurred");

        // Act
        var failure = result.TryGetError(out var error);

        // Assert
        Assert.True(failure);
        Assert.Equal("Error occurred", error);
    }

    [Fact]
    public void TryGetError_ReturnsFalseForSuccessfulResult()
    {
        // Arrange
        var result = Result<int, string>.Ok(42);

        // Act
        var failure = result.TryGetError(out var error);

        // Assert
        Assert.False(failure);
        Assert.Null(error);
    }

    [Fact]
    public void UnwrapOr_ReturnsValueForSuccessfulResult()
    {
        // Arrange
        var result = Result<int, string>.Ok(42);

        // Act
        var value = result.UnwrapOr(0);

        // Assert
        Assert.Equal(42, value);
    }

    [Fact]
    public void UnwrapOr_ReturnsDefaultForFailedResult()
    {
        // Arrange
        var result = Result<int, string>.Err("Error");

        // Act
        var value = result.UnwrapOr(99);

        // Assert
        Assert.Equal(99, value);
    }

    [Fact]
    public void UnwrapOrElse_ReturnsValueForSuccessfulResult()
    {
        // Arrange
        var result = Result<int, string>.Ok(42);

        // Act
        var value = result.UnwrapOrElse(error => error.Length);

        // Assert
        Assert.Equal(42, value);
    }

    [Fact]
    public void UnwrapOrElse_ComputesDefaultForFailedResult()
    {
        // Arrange
        var result = Result<int, string>.Err("Error");

        // Act
        var value = result.UnwrapOrElse(error => error.Length);

        // Assert
        Assert.Equal(5, value);
    }

    [Fact]
    public void OrElse_ReturnsOriginalForSuccessfulResult()
    {
        // Arrange
        var result = Result<int, string>.Ok(42);

        // Act
        var final = result.OrElse(_ => Result<int, string>.Ok(0));

        // Assert
        Assert.True(final.IsSuccess);
        Assert.Equal(42, final.UnwrapOr(0));
    }

    [Fact]
    public void OrElse_ReturnsAlternativeForFailedResult()
    {
        // Arrange
        var result = Result<int, string>.Err("Error");

        // Act
        var final = result.OrElse(_ => Result<int, string>.Ok(99));

        // Assert
        Assert.True(final.IsSuccess);
        Assert.Equal(99, final.UnwrapOr(0));
    }

    [Fact]
    public void Inspect_ExecutesActionForSuccessfulResult()
    {
        // Arrange
        var result = Result<int, string>.Ok(42);
        var inspected = 0;

        // Act
        var returned = result.Inspect(value => inspected = value);

        // Assert
        Assert.Equal(42, inspected);
        Assert.True(returned.IsSuccess);
    }

    [Fact]
    public void Inspect_DoesNotExecuteActionForFailedResult()
    {
        // Arrange
        var result = Result<int, string>.Err("Error");
        var executed = false;

        // Act
        var returned = result.Inspect(_ => executed = true);

        // Assert
        Assert.False(executed);
        Assert.True(returned.IsFailure);
    }

    [Fact]
    public void InspectErr_ExecutesActionForFailedResult()
    {
        // Arrange
        var result = Result<int, string>.Err("Error");
        var inspectedError = "";

        // Act
        var returned = result.InspectErr(error => inspectedError = error);

        // Assert
        Assert.Equal("Error", inspectedError);
        Assert.True(returned.IsFailure);
    }

    [Fact]
    public void InspectErr_DoesNotExecuteActionForSuccessfulResult()
    {
        // Arrange
        var result = Result<int, string>.Ok(42);
        var executed = false;

        // Act
        var returned = result.InspectErr(_ => executed = true);

        // Assert
        Assert.False(executed);
        Assert.True(returned.IsSuccess);
    }

    [Fact]
    public void Equals_ReturnsTrueForEqualSuccessResults()
    {
        // Arrange
        var result1 = Result<int, string>.Ok(42);
        var result2 = Result<int, string>.Ok(42);

        // Assert
        Assert.Equal(result1, result2);
        Assert.True(result1.Equals(result2));
        Assert.True(result1 == result2);
        Assert.False(result1 != result2);
    }

    [Fact]
    public void Equals_ReturnsFalseForDifferentSuccessResults()
    {
        // Arrange
        var result1 = Result<int, string>.Ok(42);
        var result2 = Result<int, string>.Ok(43);

        // Assert
        Assert.NotEqual(result1, result2);
        Assert.False(result1.Equals(result2));
        Assert.False(result1 == result2);
        Assert.True(result1 != result2);
    }

    [Fact]
    public void Equals_ReturnsTrueForEqualErrorResults()
    {
        // Arrange
        var result1 = Result<int, string>.Err("Error");
        var result2 = Result<int, string>.Err("Error");

        // Assert
        Assert.Equal(result1, result2);
        Assert.True(result1.Equals(result2));
    }

    [Fact]
    public void Equals_ReturnsFalseForSuccessAndError()
    {
        // Arrange
        var result1 = Result<int, string>.Ok(42);
        var result2 = Result<int, string>.Err("Error");

        // Assert
        Assert.NotEqual(result1, result2);
        Assert.False(result1.Equals(result2));
    }

    [Fact]
    public void GetHashCode_IsConsistentForEqualResults()
    {
        // Arrange
        var result1 = Result<int, string>.Ok(42);
        var result2 = Result<int, string>.Ok(42);

        // Assert
        Assert.Equal(result1.GetHashCode(), result2.GetHashCode());
    }

    [Fact]
    public void ToString_ReturnsFormattedStringForSuccess()
    {
        // Arrange
        var result = Result<int, string>.Ok(42);

        // Act
        var str = result.ToString();

        // Assert
        Assert.Equal("Ok(42)", str);
    }

    [Fact]
    public void ToString_ReturnsFormattedStringForError()
    {
        // Arrange
        var result = Result<int, string>.Err("Error");

        // Act
        var str = result.ToString();

        // Assert
        Assert.Equal("Err(Error)", str);
    }

    [Fact]
    public async Task TryAsync_ReturnsSuccessForSuccessfulOperation()
    {
        // Arrange
        async Task<int> Operation()
        {
            await Task.Delay(1);
            return 42;
        }

        // Act
        var result = await Result<int, string>.TryAsync(Operation, ex => ex.Message);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.UnwrapOr(0));
    }

    [Fact]
    public async Task TryAsync_ReturnsErrorForFailedOperation()
    {
        // Arrange
        async Task<int> Operation()
        {
            await Task.Delay(1);
            throw new InvalidOperationException("Test error");
        }

        // Act
        var result = await Result<int, string>.TryAsync(Operation, ex => ex.Message);

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetError(out var error));
        Assert.Contains("Test error", error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TryAsync_OperationCancellation_PropagatesWithoutMapping(bool withToken)
    {
        var mapped = false;
        string Map(Exception _) { mapped = true; return "error"; }
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Task<int> SynchronousCancellation() => throw new OperationCanceledException();
        Task<int> AsynchronousCancellation() => Task.FromCanceled<int>(cts.Token);
        foreach (var operation in new Func<Task<int>>[] { SynchronousCancellation, AsynchronousCancellation })
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => withToken
                ? Result<int, string>.TryAsync(operation, Map, CancellationToken.None)
                : Result<int, string>.TryAsync(operation, Map));
        }
        Assert.False(mapped);
    }

    [Fact]
    public async Task TryAsync_TokenIsCheckedBeforeInvocationOnly()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var called = false;
        Task<int> Operation() { called = true; return Task.FromResult(1); }
        string Map(Exception _) { called = true; return "error"; }

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Result<int, string>.TryAsync(Operation, Map, cts.Token));
        Assert.Equal(cts.Token, exception.CancellationToken);
        Assert.False(called);

        using var later = new CancellationTokenSource();
        var completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = Result<int, string>.TryAsync(() => completion.Task, Map, later.Token);
        later.Cancel();
        completion.SetResult(42);
        Assert.Equal(42, (await pending).UnwrapOr(0));
    }

    [Fact]
    public async Task TryAsync_TokenOverload_MapsErrorsAndValidatesArguments()
    {
        var failure = new InvalidOperationException("failed");
        var result = await Result<int, string>.TryAsync(() => Task.FromException<int>(failure), ex => ex.Message, CancellationToken.None);
        Assert.True(result.TryGetError(out var error));
        Assert.Equal("failed", error);
        Assert.Equal("operation", (await Assert.ThrowsAsync<ArgumentNullException>(() => Result<int, string>.TryAsync(null!, _ => "error", CancellationToken.None))).ParamName);
        Assert.Equal("errorHandler", (await Assert.ThrowsAsync<ArgumentNullException>(() => Result<int, string>.TryAsync(() => Task.FromResult(1), null!, CancellationToken.None))).ParamName);
        var mapperFailure = new InvalidOperationException("mapper failed");
        Assert.Same(mapperFailure, await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Result<int, string>.TryAsync(() => Task.FromException<int>(failure), _ => throw mapperFailure, CancellationToken.None)));
    }

    [Fact]
    public void Try_ReturnsSuccessForSuccessfulOperation()
    {
        // Arrange
        int Operation() => 42;

        // Act
        var result = Result<int, string>.Try(Operation, ex => ex.Message);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.UnwrapOr(0));
    }

    [Fact]
    public void Try_ReturnsErrorForFailedOperation()
    {
        // Arrange
        static int Operation() => throw new InvalidOperationException("Test error");

        // Act
        var result = Result<int, string>.Try(Operation, ex => ex.Message);

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetError(out var error));
        Assert.Contains("Test error", error);
    }


    [Fact]
    public void ImplicitConversion_FromValue_CreatesSuccessfulResult()
    {
        // Act
        Result<int, string> result = 42;

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var value));
        Assert.Equal(42, value);
    }

    [Fact]
    public void ImplicitConversion_FromError_CreatesFailedResult()
    {
        // Act
        Result<int, string> result = "Error occurred";

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetError(out var error));
        Assert.Equal("Error occurred", error);
    }

    [Fact]
    public void ImplicitConversion_WithComplexType_WorksCorrectly()
    {
        // Arrange
        var person = new Person { Name = "John", Age = 30 };

        // Act
        Result<Person, string> result = person;

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var value));
        Assert.Equal("John", value.Name);
        Assert.Equal(30, value.Age);
    }

    [Fact]
    public void ImplicitConversion_CanBeUsedInReturnStatements()
    {
        // Act
        var successResult = GetSuccessResult();
        var errorResult = GetErrorResult();

        // Assert
        Assert.True(successResult.IsSuccess);
        Assert.Equal(100, successResult.UnwrapOr(0));
        Assert.True(errorResult.IsFailure);
        Assert.True(errorResult.TryGetError(out var error));
        Assert.Equal("Something went wrong", error);

        // Local functions using implicit conversion
        static Result<int, string> GetSuccessResult()
        {
            return 100;
        }

        static Result<int, string> GetErrorResult()
        {
            return "Something went wrong";
        }
    }

    [Fact]
    public void ImplicitConversion_CanBeUsedWithNullableTypes()
    {
        // Act
        Result<string?, int> resultWithNull = null;
        Result<int, string?> errorWithNull = null;

        // Assert
        Assert.True(resultWithNull.IsSuccess);
        Assert.True(resultWithNull.TryGetValue(out var value));
        Assert.Null(value);

        Assert.True(errorWithNull.IsFailure);
        Assert.True(errorWithNull.TryGetError(out var error));
        Assert.Null(error);
    }

    [Fact]
    public void ImplicitConversion_WorksInMethodParameters()
    {
        // Act
        var successResult = ProcessResult(42);
        var errorResult = ProcessResult("Failed");

        // Assert
        Assert.Equal("Success: 42", successResult);
        Assert.Equal("Error: Failed", errorResult);

        // Local function accepting Result via implicit conversion
        static string ProcessResult(Result<int, string> result)
        {
            return result.Match(
                v => $"Success: {v}",
                e => $"Error: {e}"
            );
        }
    }


    // -----------------------------------------------------------------------
    // Match(Action<T>, Action<E>) — void overload
    // -----------------------------------------------------------------------

    [Fact]
    public void MatchAction_Success_InvokesSuccessAction()
    {
        // Arrange
        var result = Result<int, string>.Ok(42);
        var captured = 0;

        // Act
        result.Match(
            value => captured = value,
            _ => captured = -1
        );

        // Assert
        Assert.Equal(42, captured);
    }

    [Fact]
    public void MatchAction_Failure_InvokesFailureAction()
    {
        // Arrange
        var result = Result<int, string>.Err("boom");
        var captured = string.Empty;

        // Act
        result.Match(
            _ => captured = "should not run",
            error => captured = error
        );

        // Assert
        Assert.Equal("boom", captured);
    }

    [Fact]
    public void MatchAction_Success_DoesNotInvokeFailureAction()
    {
        // Arrange
        var result = Result<int, string>.Ok(1);
        var failureCalled = false;

        // Act
        result.Match(
            _ => { },
            _ => failureCalled = true
        );

        // Assert
        Assert.False(failureCalled);
    }

    [Fact]
    public void MatchAction_Failure_DoesNotInvokeSuccessAction()
    {
        // Arrange
        var result = Result<int, string>.Err("error");
        var successCalled = false;

        // Act
        result.Match(
            _ => successCalled = true,
            _ => { }
        );

        // Assert
        Assert.False(successCalled);
    }

    [Fact]
    public void MatchAction_NullSuccessAction_ThrowsArgumentNullException()
    {
        // Arrange
        var result = Result<int, string>.Ok(42);

        // Act & Assert
        var ex = Assert.Throws<ArgumentNullException>(() =>
            result.Match(null!, _ => { })
        );
        Assert.Equal("success", ex.ParamName);
    }

    [Fact]
    public void MatchAction_NullFailureAction_ThrowsArgumentNullException()
    {
        // Arrange
        var result = Result<int, string>.Ok(42);

        // Act & Assert
        var ex = Assert.Throws<ArgumentNullException>(() =>
            result.Match(_ => { }, null!)
        );
        Assert.Equal("failure", ex.ParamName);
    }

    [Fact]
    public void MatchAction_Success_AllowsSideEffectsOnSuccessValue()
    {
        // Arrange
        var result = Result<int, string>.Ok(10);
        var sideEffects = new List<int>();

        // Act
        result.Match(
            value => sideEffects.Add(value * 3),
            _ => sideEffects.Add(-1)
        );

        // Assert
        Assert.Single(sideEffects);
        Assert.Equal(30, sideEffects[0]);
    }

    [Fact]
    public void MatchAction_Failure_AllowsSideEffectsOnErrorValue()
    {
        // Arrange
        var result = Result<int, string>.Err("not found");
        var log = new List<string>();

        // Act
        result.Match(
            _ => log.Add("ok"),
            error => log.Add($"logged: {error}")
        );

        // Assert
        Assert.Single(log);
        Assert.Equal("logged: not found", log[0]);
    }

    [Fact]
    public void MatchAction_ReturnsVoid_CanBeUsedForSideEffectsOnly()
    {
        // Arrange
        var result = Result<string, int>.Ok("hello");
        var seen = string.Empty;

        // Act — no return value, just side effects
        result.Match(
            v => seen = v.ToUpperInvariant(),
            _ => seen = "error"
        );

        // Assert
        Assert.Equal("HELLO", seen);
    }

    private class Person
    {
        public string Name { get; init; } = string.Empty;
        public int Age { get; init; }
    }
}