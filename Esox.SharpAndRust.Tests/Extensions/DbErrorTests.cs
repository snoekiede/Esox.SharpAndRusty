using System.Data.Common;
using Esox.SharpAndRusty.EntityFrameworkCore.Types;
using Esox.SharpAndRusty.Types;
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

    [Fact]
    public void FromException_WhenInnerMessageContainsConstraint_ExtractsInnerName()
    {
        var inner = new InvalidOperationException("violated constraint 'FK_Inner'");
        var wrapper = new DbUpdateException("An error occurred while saving the entity changes.", inner);
        var error = DbError.FromException(wrapper);
        Assert.Equal(DbErrorKind.ConstraintViolation, error.Kind);
        Assert.Equal("FK_Inner", error.ConstraintName);
        Assert.Same(wrapper, error.Exception);
    }

    [Theory]
    [InlineData("duplicate key value violates unique constraint \"users_email_key\"", "users_email_key")]
    [InlineData("violated CONSTRAINT \"fk_users\"", "fk_users")]
    [InlineData("conflicted with constraint 'FK_Users'", "FK_Users")]
    [InlineData("violated constraint \"\"", null)]
    [InlineData("violated constraint \"unfinished'", null)]
    [InlineData("violated constraint without a quoted name", null)]
    public void FromException_ExtractsQuotedProviderConstraintNames(string message, string? expectedName)
    {
        var provider = new TestDbException(message, "23505", false);
        var direct = DbError.FromException(provider);
        var wrapper = new DbUpdateException("An error occurred while saving the entity changes.", provider);
        var wrapped = DbError.FromException(wrapper);

        Assert.Equal(DbErrorKind.ConstraintViolation, direct.Kind);
        Assert.Equal(expectedName, direct.ConstraintName);
        Assert.Equal(DbErrorKind.ConstraintViolation, wrapped.Kind);
        Assert.Equal(expectedName, wrapped.ConstraintName);
        Assert.Same(wrapper, wrapped.Exception);
    }

    [Fact]
    public void FromException_ExtractsDoubleQuotedConstraintFromNonProviderInnerException()
    {
        var wrapper = new DbUpdateException("Save failed", new Exception("violated constraint \"fk_test\""));
        var error = DbError.FromException(wrapper);
        Assert.Equal(DbErrorKind.ConstraintViolation, error.Kind);
        Assert.Equal("fk_test", error.ConstraintName);
    }

    [Theory]
    [InlineData(DbErrorKind.ConstraintViolation, ErrorKind.InvalidState)]
    [InlineData(DbErrorKind.ConcurrencyConflict, ErrorKind.InvalidState)]
    [InlineData(DbErrorKind.Timeout, ErrorKind.Timeout)]
    [InlineData(DbErrorKind.ConnectionFailure, ErrorKind.Io)]
    [InlineData(DbErrorKind.Cancelled, ErrorKind.Interrupted)]
    [InlineData(DbErrorKind.QueryFailure, ErrorKind.InvalidOperation)]
    [InlineData(DbErrorKind.UpdateFailure, ErrorKind.Other)]
    [InlineData(DbErrorKind.Unknown, ErrorKind.Other)]
    public void ToError_MapsEveryKindAndAddsMetadata(DbErrorKind kind, ErrorKind expected)
    {
        var error = new DbError("database failure", kind, IsTransient: true).ToError();
        Assert.Equal("database failure", error.Message);
        Assert.Equal(expected, error.Kind);
        Assert.True(error.TryGetMetadata("DbErrorKind", out string? originalKind));
        Assert.Equal(kind.ToString(), originalKind);
        Assert.True(error.TryGetMetadata("IsTransient", out bool transient));
        Assert.True(transient);
        Assert.False(error.TryGetMetadata("SqlErrorNumber", out int _));
        Assert.False(error.TryGetMetadata("ConstraintName", out string? _));
        Assert.Null(error.Source);
    }

    [Fact]
    public void ToError_PreservesOptionalMetadataAndExceptionChain()
    {
        var exception = new InvalidOperationException("outer", new Exception("inner"));
        var error = new DbError("database failure", DbErrorKind.ConstraintViolation, exception, 1205, "FK_Test").ToError();
        Assert.Equal("database failure", error.Message);
        Assert.Equal(ErrorKind.InvalidState, error.Kind);
        Assert.True(error.TryGetMetadata("SqlErrorNumber", out int number));
        Assert.Equal(1205, number);
        Assert.True(error.TryGetMetadata("ConstraintName", out string? name));
        Assert.Equal("FK_Test", name);
        Assert.True(error.TryGetMetadata("IsTransient", out bool transient));
        Assert.False(transient);
        Assert.NotNull(error.Source);
        Assert.Equal("outer", error.Source.Message);
        Assert.NotNull(error.Source.Source);
        Assert.Equal("inner", error.Source.Source.Message);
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

    [Fact]
    public void FromException_DoesNotTreatGenericErrorCodeAsSqlServerNumber()
    {
        var error = DbError.FromException(new NumberedDbException());
        Assert.Equal(DbErrorKind.UpdateFailure, error.Kind);
        Assert.Null(error.SqlErrorNumber);
    }

    private sealed class NumberedDbException : DbException
    {
        public override int ErrorCode => 1205;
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