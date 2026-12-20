using Esox.SharpAndRusty.Extensions;
using Esox.SharpAndRusty.Types;

namespace Esox.SharpAndRusty.Tests.Types;

public class OptionResultConversionTests
{
    [Fact]
    public void ToResult_FixedError_PreservesSomeAndNone()
    {
        var error = Error.New("missing", ErrorKind.NotFound);
        Option<object> some = new Option<object>.Some(error);
        Option<object> none = new Option<object>.None();

        var success = some.ToResult(error);
        var failure = none.ToResult(error);

        Assert.True(success.TryGetValue(out var value));
        Assert.Same(error, value);
        Assert.True(failure.TryGetError(out var actualError));
        Assert.Same(error, actualError);
    }

    [Fact]
    public void ToResult_FixedError_SomeNull_IsSuccess()
    {
        Option<string?> option = new Option<string?>.Some(null);

        var result = option.ToResult(Error.New("missing", ErrorKind.NotFound));

        Assert.True(result.TryGetValue(out var value));
        Assert.Null(value);
    }

    [Fact]
    public void ToResult_FixedError_ComposesWithSynchronousBindAndMap()
    {
        var error = Error.New("missing", ErrorKind.NotFound);
        var found = Result<Option<int>, Error>.Ok(new Option<int>.None());
        var mapped = false;

        var result = found
            .Bind(option => option.ToResult(error))
            .Map(value => { mapped = true; return value * 2; });

        Assert.True(result.TryGetError(out var actualError));
        Assert.Same(error, actualError);
        Assert.False(mapped);
    }

    [Fact]
    public async Task ToResult_ComposesWithAsyncBindAndMap_ForSuccess()
    {
        var found = Result<Option<int>, Error>.Ok(new Option<int>.Some(21));
        var factoryCalls = 0;

        var result = await Task.FromResult(found)
            .BindAsync(option => option.ToResult(() => { factoryCalls++; return Error.New("missing"); }))
            .MapAsync(value => value * 2);

        Assert.True(result.TryGetValue(out var value));
        Assert.Equal(42, value);
        Assert.Equal(0, factoryCalls);
    }

    [Fact]
    public async Task ToResult_ComposesWithAsyncBindAndMap_ForExistingError()
    {
        var error = Error.New("repository failed");
        var found = Result<Option<int>, Error>.Err(error);
        var factoryCalls = 0;
        var mapped = false;

        var result = await Task.FromResult(found)
            .BindAsync(option => option.ToResult(() => { factoryCalls++; return Error.New("missing"); }))
            .MapAsync(value => { mapped = true; return value * 2; });

        Assert.True(result.TryGetError(out var actualError));
        Assert.Same(error, actualError);
        Assert.Equal(0, factoryCalls);
        Assert.False(mapped);
    }

    [Fact]
    public void ToResult_Factory_IsLazyAndPreservesError()
    {
        var error = Error.New("missing", ErrorKind.NotFound);
        Option<string?> some = new Option<string?>.Some(null);
        Option<string?> none = new Option<string?>.None();
        var calls = 0;
        Error CreateError() { calls++; return error; }

        var success = some.ToResult(CreateError);
        Assert.True(success.TryGetValue(out var value));
        Assert.Null(value);
        Assert.Equal(0, calls);

        var failure = none.ToResult(CreateError);
        Assert.True(failure.TryGetError(out var actualError));
        Assert.Same(error, actualError);
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ToResult_NullArguments_ThrowForEitherCase(bool hasValue)
    {
        Option<int> option = hasValue ? new Option<int>.Some(1) : new Option<int>.None();

        Assert.Equal("error", Assert.Throws<ArgumentNullException>(() => option.ToResult((Error)null!)).ParamName);
        Assert.Equal("errorFactory", Assert.Throws<ArgumentNullException>(() => option.ToResult((Func<Error>)null!)).ParamName);
    }

    [Fact]
    public void ToResult_FactoryException_Propagates()
    {
        Option<int> option = new Option<int>.None();
        var expected = new InvalidOperationException("factory failed");

        var actual = Assert.Throws<InvalidOperationException>(() => option.ToResult(() => throw expected));

        Assert.Same(expected, actual);
    }

    [Fact]
    public async Task ToResult_ComposesWithAsyncBindAndMap()
    {
        var error = Error.New("missing", ErrorKind.NotFound);
        var found = Result<Option<int>, Error>.Ok(new Option<int>.None());
        var mapped = false;

        var result = await Task.FromResult(found)
            .BindAsync(option => option.ToResult(() => error))
            .MapAsync(value => { mapped = true; return value * 2; });

        Assert.True(result.TryGetError(out var actualError));
        Assert.Same(error, actualError);
        Assert.False(mapped);
    }

    [Fact]
    public void OkOrElse_Some_PreservesValueWithoutCallingFactory()
    {
        var value = new object();
        Option<object> option = new Option<object>.Some(value);
        var calls = 0;

        var result = option.OkOrElse(() => { calls++; return "missing"; });

        Assert.True(result.TryGetValue(out var actual));
        Assert.Same(value, actual);
        Assert.Equal(0, calls);
    }

    [Fact]
    public void OkOrElse_SomeNull_IsSuccess()
    {
        Option<string?> option = new Option<string?>.Some(null);

        var result = option.OkOrElse(() => "missing");

        Assert.True(result.TryGetValue(out var value));
        Assert.Null(value);
    }

    [Fact]
    public void OkOrElse_None_InvokesFactoryOnceAndPreservesError()
    {
        Option<int> option = new Option<int>.None();
        var expected = new object();
        var calls = 0;

        var result = option.OkOrElse(() => { calls++; return expected; });

        Assert.True(result.TryGetError(out var error));
        Assert.Same(expected, error);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void OkOrElse_None_PreservesNullError()
    {
        Option<int> option = new Option<int>.None();

        var result = option.OkOrElse<string?>(() => null);

        Assert.True(result.TryGetError(out var error));
        Assert.Null(error);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OkOrElse_NullFactory_ThrowsForEitherCase(bool hasValue)
    {
        Option<int> option = hasValue ? new Option<int>.Some(1) : new Option<int>.None();

        var exception = Assert.Throws<ArgumentNullException>(() => option.OkOrElse<string>(null!));

        Assert.Equal("errorFactory", exception.ParamName);
    }

    [Fact]
    public void OkOrElse_None_PropagatesFactoryException()
    {
        Option<int> option = new Option<int>.None();
        var expected = new InvalidOperationException("factory failed");

        var actual = Assert.Throws<InvalidOperationException>(() => option.OkOrElse<string>(() => throw expected));

        Assert.Same(expected, actual);
    }

    [Fact]
    public void OkOrElse_ComposesWithSynchronousBindAndMap()
    {
        var found = Result<Option<int>, string>.Ok(new Option<int>.Some(21));

        var result = found.Bind(option => option.OkOrElse(() => "missing"))
            .Map(value => value * 2);

        Assert.True(result.TryGetValue(out var value));
        Assert.Equal(42, value);
    }

    [Theory]
    [InlineData(0, "invalid", 0, 0, 0)]
    [InlineData(1, "repository failed", 1, 0, 0)]
    [InlineData(2, "missing", 1, 1, 0)]
    [InlineData(3, null, 1, 0, 1)]
    public async Task OkOrElse_ComposesWithAsyncBindAndMap(
        int scenario, string? expectedError, int expectedRepositoryCalls, int expectedFactoryCalls, int expectedMapCalls)
    {
        var repositoryCalls = 0;
        var factoryCalls = 0;
        var mapCalls = 0;
        var validated = scenario == 0 ? Result<int, string>.Err("invalid") : Result<int, string>.Ok(21);

        Task<Result<Option<int>, string>> FindAsync(int value)
        {
            repositoryCalls++;
            return Task.FromResult(scenario == 1
                ? Result<Option<int>, string>.Err("repository failed")
                : Result<Option<int>, string>.Ok(scenario == 2 ? new Option<int>.None() : new Option<int>.Some(value)));
        }

        var result = await validated
            .BindAsync(FindAsync)
            .BindAsync(option => option.OkOrElse(() => { factoryCalls++; return "missing"; }))
            .MapAsync(value => { mapCalls++; return value * 2; });

        if (expectedError is null)
        {
            Assert.True(result.TryGetValue(out var value));
            Assert.Equal(42, value);
        }
        else
        {
            Assert.True(result.TryGetError(out var error));
            Assert.Equal(expectedError, error);
        }

        Assert.Equal(expectedRepositoryCalls, repositoryCalls);
        Assert.Equal(expectedFactoryCalls, factoryCalls);
        Assert.Equal(expectedMapCalls, mapCalls);
    }
}
