using Esox.SharpAndRusty.Types;

namespace Esox.SharpAndRusty.Tests.Types;

public class ResultInitializationTests
{
    [Fact]
    public void DefaultResult_ThrowsRatherThanReturningAnUninitializedError()
    {
        var results = new Result<int, string>[1];
        var result = results[0];

        Assert.Throws<InvalidOperationException>(() => result.IsSuccess);
        Assert.Throws<InvalidOperationException>(() => result.IsFailure);
        Assert.Throws<InvalidOperationException>(() => result.TryGetError(out _));
        Assert.Throws<InvalidOperationException>(() => result.Match(_ => 1, _ => 0));
        Assert.Throws<InvalidOperationException>(() => result.ToString());
        Assert.Throws<InvalidOperationException>(() => result.Equals(result));
    }

    [Fact]
    public void NullablePayloads_ArePreservedByTryGetMethods()
    {
        var success = Result<string?, string?>.Ok(null);
        var failure = Result<string?, string?>.Err(null);
        var extendedSuccess = ExtendedResult<string?, string?>.Ok(null);
        var extendedFailure = ExtendedResult<string?, string?>.Err(null);
        var validation = Validation<string?, string>.Valid(null);
        var left = new Either<string?, int>.Left(null);
        var right = new Either<int, string?>.Right(null);

        Assert.True(success.TryGetValue(out var value));
        Assert.Null(value);
        Assert.True(failure.TryGetError(out var error));
        Assert.Null(error);
        Assert.True(extendedSuccess.TryGetValue(out var extendedValue));
        Assert.Null(extendedValue);
        Assert.True(extendedFailure.TryGetError(out var extendedError));
        Assert.Null(extendedError);
        Assert.True(validation.TryGetValue(out var validationValue));
        Assert.Null(validationValue);
        Assert.True(left.TryGetLeft(out var leftValue));
        Assert.Null(leftValue);
        Assert.True(right.TryGetRight(out var rightValue));
        Assert.Null(rightValue);
    }
}
