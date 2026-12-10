using Esox.SharpAndRusty.Types;

namespace Esox.SharpAndRusty.Tests.Types;

public class OptionFallbackTests
{
    [Fact]
    public void StatusProperties_DistinguishSomeAndNone()
    {
        Option<int> some = new Option<int>.Some(42);
        Option<int> none = new Option<int>.None();

        Assert.True(some.HasValue);
        Assert.False(some.IsEmpty);
        Assert.False(none.HasValue);
        Assert.True(none.IsEmpty);
    }

    [Fact]
    public void UnwrapOr_ReturnsValueOrDefault()
    {
        Option<int> some = new Option<int>.Some(42);
        Option<int> none = new Option<int>.None();

        Assert.Equal(42, some.UnwrapOr(99));
        Assert.Equal(99, none.UnwrapOr(99));
    }

    [Fact]
    public void UnwrapOrElse_InvokesFactoryOnlyForNone()
    {
        Option<int> some = new Option<int>.Some(42);
        Option<int> none = new Option<int>.None();
        var calls = 0;
        int Fallback() => ++calls;

        Assert.Equal(42, some.UnwrapOrElse(Fallback));
        Assert.Equal(0, calls);
        Assert.Equal(1, none.UnwrapOrElse(Fallback));
        Assert.Equal(1, calls);
    }

    [Fact]
    public void UnwrapOrElse_RejectsNullFactoryForBothVariants()
    {
        Option<int> some = new Option<int>.Some(42);
        Option<int> none = new Option<int>.None();

        Assert.Equal("defaultFactory", Assert.Throws<ArgumentNullException>(() => some.UnwrapOrElse(null!)).ParamName);
        Assert.Equal("defaultFactory", Assert.Throws<ArgumentNullException>(() => none.UnwrapOrElse(null!)).ParamName);
    }

    [Fact]
    public void ExplicitSomeNull_IsPresentAndDoesNotUseFallback()
    {
        Option<string?> some = new Option<string?>.Some(null);
        var calls = 0;

        Assert.True(some.HasValue);
        Assert.False(some.IsEmpty);
        Assert.Null(some.UnwrapOr("fallback"));
        Assert.Null(some.UnwrapOrElse(() => { calls++; return "fallback"; }));
        Assert.Equal(0, calls);
    }

    [Fact]
    public void ImplicitNull_IsEmpty()
    {
        Option<string?> option = (string?)null;

        Assert.False(option.HasValue);
        Assert.True(option.IsEmpty);
        Assert.Equal("fallback", option.UnwrapOr("fallback"));
    }

    [Fact]
    public void UnwrapOrElse_PropagatesFactoryExceptionsForNone()
    {
        Option<int> option = new Option<int>.None();
        var expected = new InvalidOperationException("fallback failed");

        Assert.Same(expected, Assert.Throws<InvalidOperationException>(() => option.UnwrapOrElse(() => throw expected)));
    }
}
