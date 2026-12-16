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

- `FirstOrNoneAsync()` and `SingleOrNoneAsync()` to return `Option<T>` instead of nullable entities.
- `ExecuteSafeAsync()` and `SaveChangesSafeAsync()` to return `Result<T, DbError>` instead of throwing for common EF/SQL
  failures.

## Quick example

```csharp
using Esox.SharpAndRusty.EntityFrameworkCore.Extensions;

var userOption = await dbContext.Users
    .Where(x => x.Email == email)
    .SingleOrNoneAsync(cancellationToken);

var saveResult = await dbContext.SaveChangesSafeAsync(cancellationToken);
```

## Notes

- `Option<T>` methods are constrained to entity reference types (`where T : class`).
- `ExecuteSafeAsync()` maps `DbUpdateException`, `DbUpdateConcurrencyException`, `DbException`, timeout, cancellation,
  and query failures into `DbError`. The package does not depend on a database provider.
- `DbException.SqlState` class `23` maps to constraint violations, class `40` to concurrency conflicts, class `08` to connection failures, and `HYT00` / `HYT01` to timeouts. Serialization failures (`40001`), deadlocks (`40P01`), timeouts, and provider-reported `IsTransient` are marked transient. Other errors fall back to message-based constraint detection or update failure. The original exception, including an EF update wrapper, is retained.
- Providers differ in SQLSTATE and transient support; SQL Server error numbers are not inferred from `DbException.ErrorCode`. `SqlErrorNumber` is retained for compatibility but is null for built-in classification. Inspect `DbError.Exception` for provider-specific details or apply your own mapping. Validate retry decisions for your provider and operation.
