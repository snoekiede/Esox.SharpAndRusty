using System.Data.Common;
using Esox.SharpAndRusty.EntityFrameworkCore.Types;
using Microsoft.EntityFrameworkCore;

namespace Esox.SharpAndRusty.Tests.Extensions;

public class DbErrorTests
{
    [Fact]
    public void FromException_WhenUpdateMessageContainsConstraint_ExtractsConstraintName()
    {
        var exception = new DbUpdateException(
            "The INSERT statement conflicted with the constraint 'FK_Users_Roles'.",
            new InvalidOperationException("constraint violation"));

        var error = DbError.FromException(exception);

        Assert.Equal(DbErrorKind.ConstraintViolation, error.Kind);
        Assert.Equal("FK_Users_Roles", error.ConstraintName);
        Assert.Same(exception, error.Exception);
    }

    [Theory]
    [InlineData("23505", DbErrorKind.ConstraintViolation, false)]
    [InlineData("23503", DbErrorKind.ConstraintViolation, false)]
    [InlineData("23502", DbErrorKind.ConstraintViolation, false)]
    [InlineData("40001", DbErrorKind.ConcurrencyConflict, true)]
    [InlineData("40P01", DbErrorKind.ConcurrencyConflict, true)]
    [InlineData("08006", DbErrorKind.ConnectionFailure, false)]
    [InlineData("HYT00", DbErrorKind.Timeout, true)]
    [InlineData("HYT01", DbErrorKind.Timeout, true)]
    [InlineData("42000", DbErrorKind.UpdateFailure, false)]
    [InlineData("23", DbErrorKind.UpdateFailure, false)]
    [InlineData(null, DbErrorKind.UpdateFailure, false)]
    public void FromException_ClassifiesProviderSqlState(string? state, DbErrorKind expected, bool transient)
    {
        var provider = new TestDbException("provider failure", state, false);
        var error = DbError.FromException(provider);
        Assert.Equal(expected, error.Kind);
        Assert.Equal(transient, error.IsTransient);
        Assert.Same(provider, error.Exception);
        Assert.Null(error.SqlErrorNumber);
    }

    [Fact]
    public void FromException_UsesProviderTransienceAndPreservesUpdateWrapper()
    {
        var provider = new TestDbException("violated constraint 'fk_test'", "23503", true);
        var wrapper = new DbUpdateException("update failed", new InvalidOperationException("inner wrapper", provider));
        var error = DbError.FromException(wrapper);
        Assert.Equal(DbErrorKind.ConstraintViolation, error.Kind);
        Assert.True(error.IsTransient);
        Assert.Equal("fk_test", error.ConstraintName);
        Assert.Same(wrapper, error.Exception);
        Assert.Equal("update failed", error.Message);
        Assert.Null(error.SqlErrorNumber);
    }

    [Fact]
    public void FromException_UsesMessageFallbackWhenProviderHasNoSqlState()
    {
        var provider = new TestDbException("UNIQUE constraint failed", null, false);
        Assert.Equal(DbErrorKind.ConstraintViolation, DbError.FromException(new DbUpdateException("update failed", provider)).Kind);
    }

    [Fact]
    public void FromException_PrefersKnownSqlStateAndPreservesProviderTransience()
    {
        var provider = new TestDbException("constraint problem", "08006", true);
        var error = DbError.FromException(provider);
        Assert.Equal(DbErrorKind.ConnectionFailure, error.Kind);
        Assert.True(error.IsTransient);
    }

    [Fact]
    public void FromException_UnknownSqlStateUsesProviderTransience()
    {
        var provider = new TestDbException("provider failure", "ZZ999", true);
        var error = DbError.FromException(new DbUpdateException("update failed", provider));
        Assert.Equal(DbErrorKind.UpdateFailure, error.Kind);
        Assert.True(error.IsTransient);
    }

    private sealed class TestDbException(string message, string? sqlState, bool transient) : DbException(message)
    {
        public override string? SqlState => sqlState;
        public override bool IsTransient => transient;
    }

    [Fact]
    public void FromException_WhenUnknownException_ReturnsUnknown()
    {
        var exception = new InvalidCastException("Unexpected database provider failure.");

        var error = DbError.FromException(exception);

        Assert.Equal(DbErrorKind.Unknown, error.Kind);
        Assert.Same(exception, error.Exception);
    }

    [Fact]
    public void FromException_WhenCancellationOccurs_ReturnsCancelled()
    {
        var exception = new OperationCanceledException("Cancelled.");

        var error = DbError.FromException(exception);

        Assert.Equal(DbErrorKind.Cancelled, error.Kind);
        Assert.False(error.IsTransient);
    }
}