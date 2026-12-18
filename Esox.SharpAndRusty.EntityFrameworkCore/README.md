# Esox.SharpAndRusty.EntityFrameworkCore

Entity Framework Core integration for `Esox.SharpAndRusty`.

## License

This project is licensed under the MIT License. See `LICENSE.txt`.

## Disclaimer

This package is provided "as is" without warranty of any kind.

- Exception mapping is best-effort and provider-specific details can vary.
- `DbError` classification may differ between SQL Server, SQLite, PostgreSQL, and other providers.
- You should still validate behavior in your own environment, especially for constraint handling and retry logic.
- This package does not replace transactional design, idempotency, or proper database observability in production
  systems.

## What it adds

- `FindOrNoneAsync()`, `FirstOrNoneAsync()`, and `SingleOrNoneAsync()` to return `Option<T>` instead of nullable entities.
- `ExecuteSafeAsync()` and `SaveChangesSafeAsync()` to return `Result<T, DbError>` instead of throwing for common EF/SQL
  failures.

## Quick example

```csharp
using Esox.SharpAndRusty.EntityFrameworkCore.Extensions;

var userOption = await dbContext.Users
    .Where(x => x.Email == email)
    .SingleOrNoneAsync(cancellationToken);

var byId = await dbContext.Users.FindOrNoneAsync(id, cancellationToken);
// For composite keys, pass an array in EF Core key order:
var byCompositeKey = await dbContext.OrderLines.FindOrNoneAsync(new object?[] { orderId, lineId }, cancellationToken);

var users = await dbContext.ExecuteSafeAsync((ctx, ct) => ctx.Users.ToListAsync(ct), cancellationToken);
var saveResult = await dbContext.SaveChangesSafeAsync(cancellationToken);
```

## Notes

- `Option<T>` methods are constrained to entity reference types (`where T : class`). `FindOrNoneAsync` delegates to EF Core `FindAsync`, so it checks tracked entities first and forwards the token to EF Core. EF Core determines key validation and cancellation behavior, including for already-tracked entities.
- Typed `ExecuteSafeAsync` overloads infer the concrete context type. Existing overloads with a single explicit result type argument remain available and expose `DbContext` to the delegate.
- `ExecuteSafeAsync()` and `SaveChangesSafeAsync()` map `DbUpdateException`, `DbException`, and `TimeoutException` to `DbError`. Cancellation and other exceptions, including `InvalidOperationException`, propagate by default. This includes EF query translation failures. Tokens are checked before invoking the operation; the overload without a token parameter does not pass it to the delegate. The package does not depend on a database provider.
- To also map `InvalidOperationException` to `QueryFailure`, explicitly opt in: `dbContext.ExecuteSafeAsync((ctx, ct) => ctx.Users.ToListAsync(ct), cancellationToken, mapInvalidOperationExceptions: true)`. This maps **all** invalid-operation exceptions from the delegate, including programming errors, not just EF failures. Keep the delegate narrowly scoped. `SaveChangesSafeAsync` never opts in; use `ExecuteSafeAsync` directly if that behavior is required.
- `DbException.SqlState` class `23` maps to constraint violations, class `40` to concurrency conflicts, class `08` to connection failures, and `HYT00` / `HYT01` to timeouts. Serialization failures (`40001`), deadlocks (`40P01`), timeouts, and provider-reported `IsTransient` are marked transient. Other errors fall back to message-based constraint detection or update failure. The original exception, including an EF update wrapper, is retained. Constraint names are extracted on a best-effort basis from single- or double-quoted names in exception messages.
- Providers differ in SQLSTATE and transient support; SQL Server error numbers are not inferred from `DbException.ErrorCode`. `SqlErrorNumber` is retained for compatibility but is null for built-in classification. In particular, SQL Server deadlock 1205 is not classified by number; when the provider does not expose a matching SQLSTATE, inspect `DbError.Exception` and apply provider-specific mapping. Validate retry decisions for your provider and operation.
- `DbError.ToError()` converts to the core `Error` type. Constraint and concurrency errors map to `InvalidState`, timeout to `Timeout`, connection to `Io`, cancellation to `Interrupted`, query failure to `InvalidOperation`, and update/unknown to `Other`. The original exception becomes a source error. Metadata contains `DbErrorKind` (string) and `IsTransient` (bool), plus `SqlErrorNumber` (int) and `ConstraintName` (string) when present. For example, `(await dbContext.SaveChangesSafeAsync(ct)).MapError(error => error.ToError())` composes with `Result<int, Error>` pipelines (import `Esox.SharpAndRusty.Extensions`).
