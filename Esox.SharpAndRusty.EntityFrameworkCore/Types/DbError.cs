using System.Data.Common;
using Esox.SharpAndRusty.Types;
using Microsoft.EntityFrameworkCore;

namespace Esox.SharpAndRusty.EntityFrameworkCore.Types;

/// <summary>
/// Categorizes errors returned by database operations.
/// </summary>
public enum DbErrorKind
{
    /// <summary>A database constraint was violated.</summary>
    ConstraintViolation,
    /// <summary>A concurrency conflict prevented the operation.</summary>
    ConcurrencyConflict,
    /// <summary>The operation exceeded its time limit.</summary>
    Timeout,
    /// <summary>The database connection failed.</summary>
    ConnectionFailure,
    /// <summary>The operation was cancelled.</summary>
    Cancelled,
    /// <summary>The database update failed.</summary>
    UpdateFailure,
    /// <summary>The database query failed.</summary>
    QueryFailure,
    /// <summary>The error could not be categorized.</summary>
    Unknown
}

/// <summary>
/// Describes an error raised while executing a database operation.
/// </summary>
/// <param name="Message">A human-readable description of the error.</param>
/// <param name="Kind">The category assigned to the error.</param>
/// <param name="Exception">The originating exception, when available.</param>
/// <param name="SqlErrorNumber">Reserved for provider-specific SQL Server error numbers; the built-in classifier leaves it null.</param>
/// <param name="ConstraintName">The database constraint name, when identified.</param>
/// <param name="IsTransient">Whether retrying the operation may succeed.</param>
public sealed record DbError(
    string Message,
    DbErrorKind Kind,
    Exception? Exception = null,
    int? SqlErrorNumber = null,
    string? ConstraintName = null,
    bool IsTransient = false)
{
    /// <summary>
    /// Converts this database error to a core error, preserving database details as metadata.
    /// </summary>
    /// <returns>A core error containing the database message and classification.</returns>
    /// <remarks>
    /// Metadata keys are <c>DbErrorKind</c>, <c>IsTransient</c>, and, when available,
    /// <c>SqlErrorNumber</c> and <c>ConstraintName</c>. An originating exception becomes a source error.
    /// </remarks>
    public Error ToError()
    {
        var kind = Kind switch
        {
            DbErrorKind.ConstraintViolation or DbErrorKind.ConcurrencyConflict => ErrorKind.InvalidState,
            DbErrorKind.Timeout => ErrorKind.Timeout,
            DbErrorKind.ConnectionFailure => ErrorKind.Io,
            DbErrorKind.Cancelled => ErrorKind.Interrupted,
            DbErrorKind.QueryFailure => ErrorKind.InvalidOperation,
            _ => ErrorKind.Other
        };

        var error = Exception is null
            ? Error.New(Message, kind)
            : Error.FromException(Exception).WithContext(Message).WithKind(kind);
        error = error.WithMetadata("DbErrorKind", Kind.ToString()).WithMetadata("IsTransient", IsTransient);
        if (SqlErrorNumber is { } number)
        {
            error = error.WithMetadata("SqlErrorNumber", number);
        }

        if (ConstraintName is { } constraintName)
        {
            error = error.WithMetadata("ConstraintName", constraintName);
        }

        return error;
    }

    /// <summary>
    /// Creates a database error from an exception raised during an operation.
    /// </summary>
    /// <param name="exception">The exception to classify.</param>
    /// <returns>A categorized database error containing the original exception.</returns>
    public static DbError FromException(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        if (exception is OperationCanceledException)
        {
            return new DbError("Database operation was cancelled", DbErrorKind.Cancelled, exception);
        }

        if (exception is TimeoutException)
        {
            return new DbError(exception.Message, DbErrorKind.Timeout, exception, IsTransient: true);
        }

        if (exception is DbUpdateConcurrencyException)
        {
            return new DbError(
                "Database concurrency conflict occurred",
                DbErrorKind.ConcurrencyConflict,
                exception,
                IsTransient: true);
        }

        if (exception is DbUpdateException dbUpdateException)
        {
            return FromDbUpdateException(dbUpdateException);
        }

        if (exception is DbException dbException)
        {
            return FromDbException(dbException, exception, DbErrorKind.UpdateFailure);
        }

        if (exception is InvalidOperationException)
        {
            return new DbError(exception.Message, DbErrorKind.QueryFailure, exception);
        }

        return new DbError(exception.Message, DbErrorKind.Unknown, exception);
    }

    private static DbError FromDbUpdateException(DbUpdateException exception)
    {
        for (var inner = exception.InnerException; inner is not null; inner = inner.InnerException)
            if (inner is DbException dbException)
            {
                return FromDbException(dbException, exception, DbErrorKind.UpdateFailure);
            }

        if (LooksLikeConstraintViolation(exception.Message) ||
            LooksLikeConstraintViolation(exception.InnerException?.Message))
        {
            return new DbError(
                exception.Message,
                DbErrorKind.ConstraintViolation,
                exception,
                ConstraintName: TryExtractConstraintName(exception.InnerException?.Message) ?? TryExtractConstraintName(exception.Message));
        }

        return new DbError(exception.Message, DbErrorKind.UpdateFailure, exception);
    }

    private static DbError FromDbException(DbException providerException, Exception original, DbErrorKind fallback)
    {
        var state = providerException.SqlState;
        var kind = state switch
        {
            { Length: 5 } when state.StartsWith("23", StringComparison.Ordinal) => DbErrorKind.ConstraintViolation,
            { Length: 5 } when state.StartsWith("40", StringComparison.Ordinal) => DbErrorKind.ConcurrencyConflict,
            { Length: 5 } when state.StartsWith("08", StringComparison.Ordinal) => DbErrorKind.ConnectionFailure,
            "HYT00" or "HYT01" => DbErrorKind.Timeout,
            _ when LooksLikeConstraintViolation(providerException.Message) || LooksLikeConstraintViolation(original.Message) => DbErrorKind.ConstraintViolation,
            _ => fallback
        };

        return new DbError(
            original.Message,
            kind,
            original,
            ConstraintName: TryExtractConstraintName(providerException.Message) ?? TryExtractConstraintName(original.Message),
            IsTransient: providerException.IsTransient || state is "40001" or "40P01" or "HYT00" or "HYT01");
    }

    private static bool LooksLikeConstraintViolation(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return false;
        }

        return message.Contains("constraint", StringComparison.OrdinalIgnoreCase)
               || message.Contains("unique", StringComparison.OrdinalIgnoreCase)
               || message.Contains("duplicate", StringComparison.OrdinalIgnoreCase)
               || message.Contains("foreign key", StringComparison.OrdinalIgnoreCase)
               || message.Contains("primary key", StringComparison.OrdinalIgnoreCase);
    }

    private static string? TryExtractConstraintName(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return null;
        }

        const string marker = "constraint '";
        var markerIndex = message.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        var quote = '\'';
        if (markerIndex < 0)
        {
            markerIndex = message.IndexOf("constraint \"", StringComparison.OrdinalIgnoreCase);
            quote = '"';
        }
        if (markerIndex < 0)
        {
            return null;
        }

        var start = markerIndex + marker.Length;
        var end = message.IndexOf(quote, start);
        if (end <= start)
        {
            return null;
        }

        return message[start..end];
    }
}