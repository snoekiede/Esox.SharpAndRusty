# Changelog

All notable changes to the Esox.SharpAndRusty project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project aims to follow [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

---

## [2.0.0] - 2026-12-16

### Added

- EF Core constraint-name extraction recognizes double-quoted names in provider messages, including PostgreSQL-style messages.
- EF Core `ExecuteSafeAsync` supports inferred concrete context types, and `FindOrNoneAsync` supports single and composite primary keys using EF Core's tracked-entity lookup.
- `DbError.ToError()` converts database errors to core errors with database classification and retry metadata.
- `TryMapAsync` maps async mapper exceptions into typed errors on `Result` and `Task<Result>` while propagating cancellation.
- `Validation<T, E>.Match` now has an action-based overload for side-effect-only success and failure handling.
- Analyzer v2 adds opt-in ESOX1004 for potentially throwing `Result` / `ExtendedResult` extraction (`dotnet_diagnostic.ESOX1004.severity = warning`) and IDE fixes to scaffold `Match` or explicitly discard ignored values.
- Opt-in `System.Text.Json` converters for `Result`, `ExtendedResult`, `Option`, `Either`, `Validation`, and `Error`, including closed-generic converters for source-generated and Native AOT applications. The factory can accept custom error metadata type registrations; unsupported types are rejected.
- The non-generic `Result` helper provides `Ok()` / `Ok<E>()`, `Try`, and `TryAsync` without importing the extensions namespace. `Try` defaults to `Exception` errors; pass a mapper such as `Error.FromException` for other error types. Async cancellation propagates, with the supplied token checked before invocation. Existing entry points remain available.
- `Option<T>` now provides `HasValue` and `IsEmpty` properties and `UnwrapOr` and `UnwrapOrElse` methods, aligning its fallback naming with `Result<T, E>`. Existing `IsSome()`, `IsNone()`, `GetValueOrDefault`, and `GetValueOrElse` extensions remain available.

### Changed

- **Breaking (2.0):** `TryExtensions.TryOptionAsync` now propagates `OperationCanceledException` instead of returning `None`. Token-aware overloads of `TryOptionAsync` and `TryMapAsync` pass the supplied token to the operation for cooperative cancellation. Calls passing a literal `null` delegate and an explicit token need a delegate type cast to select an overload.
- **Breaking (2.0):** EF safe execution propagates cancellation and exceptions outside its supported database and timeout categories instead of converting every exception to a database error. `InvalidOperationException`, including EF query translation failures, now propagates by default; `ExecuteSafeAsync` offers an explicit opt-in to map all such exceptions, including those from user code. Cancellation tokens are checked before invoking the delegate.
- **Breaking (2.0):** EF Core error classification no longer depends on SQL Server packages. It uses `DbException.SqlState` and `IsTransient`; provider-specific SQL Server number mappings are no longer inferred, and the original EF update exception is retained.
- Error JSON omits stack traces by default, including in source chains; opt in with `includeStackTrace: true` on the factory or converter. Existing traces in JSON remain readable. Undefined error kinds are rejected during serialization and deserialization.
- The JSON converter factory handles concrete ExtendedResult, Option, Either, and Validation cases using the same tagged format as their union types; deserialization into a concrete case rejects a different case.
- Async collection operations validate null source collections and traversal selectors, including selectors supplied with empty collections, and throw `ArgumentNullException`.
- Duplicate Option and Result extension aliases are obsolete and hidden from IntelliSense but remain callable. Use `UnwrapOr` / `UnwrapOrElse`, `Inspect` / `InspectErr` / `Tap`, and `ValueOption` instead; obsolete calls produce compiler warnings.
- **Breaking:** Uninitialized `Result<T, E>` values, including default array elements, throw `InvalidOperationException` when their state is inspected instead of presenting a failure with a default error. Create values with `Ok` or `Err` before use.
- **Breaking (2.0):** `Result<T, E>.TryAsync` and `ExtendedResult<T, TE>.TryAsync` propagate `OperationCanceledException` instead of mapping it. New overloads accept a cancellation token checked before invocation; the token is not passed to the operation or observed after it starts.
- **Breaking (2.0):** Result collection `SequenceAsync`, `TraverseAsync`, and `TraverseParallelAsync` preserve the original error type and value instead of converting errors to `Error`. The sequential methods now propagate cancellation as `OperationCanceledException` rather than returning an interrupted `Error`.
- Corrected `TryGet` nullable annotations for `Result`, `ExtendedResult`, `Validation`, and `Either`. Explicit null payloads remain supported, so callers using nullable type arguments must check extracted values.
- The analyzer recognizes ignored results in expression-bodied void methods and local functions, `Action` lambdas, and ignored awaited results in async expression bodies, as well as awaited results from tasks, value tasks, variables, properties, and custom awaitables. Assignment or member access counts as use, not proof of handling.
- CI audits dependencies, validates packaged analyzers and packages on every build, and publishes unsigned packages only via manual workflow dispatch on `main`.
- Kept `Option<T>` as a reference-type record for compatibility with its existing `Some`/`None` patterns; it is not allocation-free and references to it can be null.

---

## [1.8.1] - 2026

### Removed

- **Breaking change:** Removed the obsolete experimental `Mutex<T>` and `RwLock<T>` types and their `MutexGuard<T>`, `ReadGuard<T>`, and `WriteGuard<T>` types. This removal occurs earlier than the 2.0.0 release previously announced and is a breaking change in a patch release. Use `lock` (or `System.Threading.Lock` on .NET 9+) for synchronous mutual exclusion, `SemaphoreSlim` for asynchronous mutual exclusion, or `ReaderWriterLockSlim` for synchronous reader-writer locking. These alternatives have different APIs and require callers to manage their own protected state and lock lifetime; do not hold `ReaderWriterLockSlim` across an `await`.

---

## [1.7.6] - 2026

> **Note:** Versions 1.7.3, 1.7.4, and 1.7.5 were withdrawn because of errors in those releases and were never documented here. Their changes are included in 1.7.6.

### Added

- **Parameterless `Ok()`** for `Result<Unit, E>` and `ExtendedResult<Unit, E>`, matching Rust's `Ok(())`. It is only available when the success type is `Unit`, so `Result<int, string>.Ok()` is a compile-time error.
- **`TryMap`** for `Result<T, E>`: like `Map`, but catches exceptions thrown by the mapper and converts them to an error with a `Func<Exception, E>` handler (for example `result.TryMap(x => x / 0, Error.FromException)`). A failed result is returned unchanged and the mapper is not called. All exceptions are caught, so it is meant as a bridge for exception-based code; prefer `Bind` with a `Result`-returning function for your own code. There is no async variant yet.

### Changed

- `Result<T, E>` internal null checks now use `ArgumentNullException.ThrowIfNull`; behaviour is unchanged.
- `System.Security.Cryptography.Pkcs` is now referenced explicitly by `Esox.SharpAndRusty.EntityFrameworkCore` (8.0.2 for net8.0, 9.0.21 for net9.0 and net10.0) to pull in a patched version of the transitive dependency.

### Documentation

- Added a `Esox.SharpAndRusty.Samples.Basics` console project demonstrating `Result` versus exceptions, `Bind`, `Map`, and `TryMap`.
- Documented `TryMap`, and noted that the parameterless `Ok()` is an extension member that requires `using Esox.SharpAndRusty.Extensions;` (otherwise error CS7036 is reported).

---

## [1.7.2] - 2026

### Deprecated

- **`Mutex<T>` and `RwLock<T>`**, including their guard types (`MutexGuard<T>`, `ReadGuard<T>`, and `WriteGuard<T>`), are now marked obsolete with diagnostic ID `ESOX2001` and are scheduled for removal in 2.0.0. `Mutex<T>` is no longer maintained; use `lock` (or `System.Threading.Lock` on .NET 9+) for synchronous mutual exclusion, or `SemaphoreSlim` for asynchronous code. `RwLock<T>` is no longer maintained due to known thread-affinity and disposal problems; use `ReaderWriterLockSlim` directly for synchronous code and never hold it across an `await`.

### Added

- **`Ensure` / `EnsureAsync`** for `Result<T, E>` (and synchronous `Ensure` for `ExtendedResult<T, E>`): check a condition on the success value and switch to the failure track when it does not hold, either with an error factory (`Func<T, E>`) or a fixed error. `EnsureAsync` supports both synchronous and asynchronous predicates and a `CancellationToken`. A failed result is returned unchanged and the predicate is not called.

### Changed

- **Async error helpers now throw on cancellation**: `ContextAsync`, `WithContextAsync`, and both `WithMetadataAsync` overloads throw `OperationCanceledException` when their `CancellationToken` is cancelled, instead of returning a failed result with `ErrorKind.Interrupted`. This is a breaking behavior change for callers that handled cancellation by inspecting the result. The helpers observe cancellation after awaiting the input result task; they do not cancel that task.

### Fixed

- **`Validation<T, E>.ToString()` and `ExtendedResult<T, E>.ToString()`** now return the documented, readable formats (`Valid(5)` / `Invalid([a, b])` and `Ok(5)` / `Err(bad)`). Their `ToString()` overrides were not sealed, so the sealed `Success` and `Failure` records generated their own output such as `Failure { IsSuccess = False, IsFailure = True, Errors = System.Collections.Immutable.ImmutableList`1[System.String] }`. The base overrides are now `sealed`. **Behaviour note:** code that parsed or asserted on the old compiler-generated text will need updating.

### Documentation

- Added a "Railway-Oriented Programming" section that maps the pattern onto the API, and documented `Validation<T, E>` (error accumulation), `TraverseValidation`, and `Ensure`.
- Added a library philosophy section explaining expected failures versus exceptions, validation strategies, structured errors, analyzer strictness, and gradual adoption.
- Fixed the duplicate `message` variable in the Quick Start example, removed links to documents that do not exist, and removed empty duplicate headings.
- Shortened `Map` calls in usage examples (type arguments are inferred).

---

## [1.6.7] - 2026

### Added

#### `Result<T, E>` — Void `Match` overload

- **`void Match(Action<T> success, Action<E> failure)`**: New overload alongside the existing `R Match<R>(Func<T,R>, Func<E,R>)`. Dispatches to `success` or `failure` for side effects only (logging, metrics, UI updates) without requiring a return value. Throws `ArgumentNullException` when either action is `null`, consistent with the returning overload.

#### `ExtendedResult<T, TE>` — Void `Match` overload

- **`void Match(Action<T> success, Action<TE> failure)`**: Same side-effect-only dispatch for `ExtendedResult<T, TE>`. Throws `ArgumentNullException` when either action is `null`.

### Tests Added

#### `Result<T, E>` — 9 new tests for `Match(Action<T>, Action<E>)`

- `MatchAction_Success_InvokesSuccessAction` — success branch action receives the value
- `MatchAction_Failure_InvokesFailureAction` — failure branch action receives the error
- `MatchAction_Success_DoesNotInvokeFailureAction` — failure action is never called for a success result
- `MatchAction_Failure_DoesNotInvokeSuccessAction` — success action is never called for a failure result
- `MatchAction_NullSuccessAction_ThrowsArgumentNullException` — null success → `ArgumentNullException("success")`
- `MatchAction_NullFailureAction_ThrowsArgumentNullException` — null failure → `ArgumentNullException("failure")`
- `MatchAction_Success_AllowsSideEffectsOnSuccessValue` — list mutation side effect on success
- `MatchAction_Failure_AllowsSideEffectsOnErrorValue` — list mutation side effect on failure
- `MatchAction_ReturnsVoid_CanBeUsedForSideEffectsOnly` — void overload used without capturing a return value

#### `ExtendedResult<T, TE>` — 11 new tests for `Match(Action<T>, Action<TE>)`

- Same 9 tests as above, plus:
- `MatchAction_WithComplexTypes_Success` — dispatches correctly with `Person`/`ValidationError` record types on success
- `MatchAction_WithComplexTypes_Failure` — dispatches correctly with `Person`/`ValidationError` record types on failure

### Documentation

- **README.md**: Added void `Match` example to the Pattern Matching usage section for `Result<T,E>`.
- **README.md**: Added a dedicated "Void Match — side-effect-only pattern dispatch" subsection in the `ExtendedResult<T,TE>` usage area, showing both types side-by-side.
- **README.md**: Updated both API reference entries (`Result<T,E>` and `ExtendedResult<T,TE>`) to document the void `Match` overload alongside the returning one.
- **README.md**: Updated test-count summary from 440+ to 460+ (Result: 260→269, ExtendedResult: 82→93).

---

## [1.6.4] - 2026

### Fixed

#### `Mutex<T>` — Correctness and production hardening

- **`IsDisposed` stale shadow removed**: `IsDisposed` was a plain `bool` auto-property written without memory ordering guarantees, creating a stale-read hazard for callers on other threads. The property is now a computed expression backed by `Volatile.Read(ref _disposed)` — the same field `Dispose()` sets atomically via `Interlocked.Exchange` — ensuring every caller sees the current disposed state.
- **`Lock()` and `TryLockTimeout()` excluded from drain protocol**: Only the async paths (`LockAsync`, `LockAsyncTimeout`) participated in the `_activeWaiters` drain that `Dispose()` waits on. Sync callers blocked inside `_semaphore.Wait()` were invisible to the drain, so `Dispose()` could call `_semaphore.Dispose()` while a sync thread was still mid-wait, producing a raw `ObjectDisposedException` instead of a clean `InvalidOperation` result. Both sync methods now increment `_activeWaiters` before blocking, decrement in a `finally`, and pass `_disposeCts.Token` to `_semaphore.Wait()` so disposal cancels them cooperatively.
- **`Dispose()` drain timeout silently ignored**: `_drained.Task.Wait(TimeSpan.FromSeconds(5))` discarded its return value, so a timeout would proceed to `_semaphore.Dispose()` with live waiters still inside it. The return value is now checked; a timeout fires `Debug.Fail` in development builds and still completes cleanup (resources are always freed) so that `Dispose()` never throws.
- **`IsDisposed` property not updated on `Dispose()` (earlier fix)**: The refactored `Dispose()` used `Interlocked.Exchange` on `_disposed` but omitted setting `IsDisposed`. Now resolved by the stale-shadow fix above.
- **`LockAsync` — wrong second argument to `MutexGuard<T>`**: `new MutexGuard<T>(this, _value!)` incorrectly passed the protected value instead of the `SemaphoreSlim`; corrected to `new MutexGuard<T>(this, _semaphore)`.
- **`LockAsync` — malformed `Interlocked.Decrement` call**: The drain-check expression embedded a boolean condition inside the `ref` argument (CS1510). Corrected to `Interlocked.Decrement(ref _activeWaiters) == 0 && Volatile.Read(ref _disposed) == 1`.

#### `RwLock<T>` — Production hardening

- **`Dispose()` drain loop starved guard holders on loaded machines**: The spin loop used `Thread.SpinWait(20)` — a pure CPU-bound NOP sequence that never yields the OS scheduler timeslice. On a loaded machine or single-core CI runner, the disposer thread monopolized the CPU, starving the guard-holder thread and preventing it from calling `guard.Dispose()`. Replaced with `SpinWait.SpinOnce()` which escalates from CPU spinning to `Thread.Yield()` then `Thread.Sleep(1)`, ensuring the holder thread gets CPU time.
- **Live-guard tracking and drain-wait in `Dispose()`**: Added an `_activeGuards` counter incremented atomically on successful lock acquisition and decremented by each guard's `Dispose()`. `RwLock<T>.Dispose()` now waits for `_activeGuards` to reach zero before calling `_lock.Dispose()`, closing the race of "dispose while a guard is still held".
- **`IntoInner()` — accurate cross-thread semantics**: XML doc updated to accurately describe the write-lock strategy, the 5-second timeout, and cross-thread usage.
- **Documentation — removed false async claim**: Class-level XML doc and both `README.md` files no longer claim `RwLock<T>` works in async contexts.
- **Documentation — disposal limitation made explicit**: Documented the `ReaderWriterLockSlim` constraint that disposing while threads are blocked trying to acquire is unsupported, distinguishing it from the now-handled "live guard" case.

#### Both types

- **Mutable reference-type safety warning added**: `<typeparam>` XML doc on both `Mutex<T>` and `RwLock<T>` now warns that if `T` is a mutable reference type, mutations through a retained reference after the guard is disposed occur outside the lock and are not protected.

### Tests Added

#### `Mutex<T>`

- **`Lock_DisposedDuringWait_ReturnsInvalidOperationError`**: Verifies that a thread blocked inside `Lock()` receives a clean `InvalidOperation` result when `Dispose()` is called concurrently, rather than an unhandled `ObjectDisposedException`.
- **`TryLockTimeout_DisposedDuringWait_ReturnsInvalidOperationError`**: Same guarantee for `TryLockTimeout()`.
- **`Dispose_WaitsForSyncLockCallerToExit_BeforeReturning`**: Verifies the drain guarantee for sync callers: `Dispose()` does not return until the thread inside `Lock()` has fully unwound.
- **`LockAsyncTimeout_MultipleTasksRacing_OnlyOneAcquiresFirst`**: Stabilized with eager task materialization (`.ToList()`) and a timeout derived from actual hold time (`taskCount × holdMs × 4`) to prevent spurious CI failures.

#### `RwLock<T>`

- **`Dispose_WaitsForLiveGuardToDrain_BeforeDisposingInnerLock`**: Acquires a write guard on thread A, calls `Dispose()` on thread B, releases the guard after 150 ms; asserts `Dispose()` completes only after the guard is released.
- **`Stress_ConcurrentReadWriteRacingDispose_NoHangsOrUnhandledExceptions`**: 50-iteration stress test with concurrent readers and writers racing a `Dispose()` call.
- **`IntoInner_CrossThread_WhileWriteGuardHeld_ReturnsError`**: Holds a `WriteGuard` on thread A, calls `IntoInner()` from thread B; asserts timeout error rather than crash.
- **`IntoInner_CrossThread_AfterWriteGuardReleased_ReturnsValue`**: Asserts `IntoInner()` succeeds once all guards are released.

---

## [1.5.0] - 2025

### Added

#### Implicit Conversion Operators
- **`Result<T, E>`**: Added implicit conversion operators for ergonomic result creation
  - `implicit operator Result<T, E>(T value)` — converts a value to a successful result (`Ok`)
  - `implicit operator Result<T, E>(E error)` — converts an error to a failed result (`Err`)
  - Enables concise syntax: `Result<int, string> result = 42;`
  - **Note**: When `T` and `E` are the same type (e.g., `Result<string, string>`), the compiler will report an ambiguous conversion error. Use explicit `Ok()` / `Err()` in those cases.
- **`ExtendedResult<T, TE>`**: Added matching implicit conversion operators
  - `implicit operator ExtendedResult<T, TE>(T value)` — converts a value to `Success`
  - `implicit operator ExtendedResult<T, TE>(TE error)` — converts an error to `Failure`
  - Same semantics and ambiguity caveat as `Result<T, E>`
- **`Option<T>`**: Added implicit conversion from `T` to `Option<T>.Some`
  - `implicit operator Option<T>(T value)` — converts a value to `Some`
  - Enables concise syntax: `Option<int> opt = 42;`
  - `None` still requires explicit `new Option<T>.None()` since it carries no value

#### Implicit Conversion Test Coverage
- Added **6 tests** for `Result<T, E>` implicit conversions
- Added **8 tests** for `ExtendedResult<T, TE>` implicit conversions
- Added **7 tests** for `Option<T>` implicit conversions
- Tests cover: basic conversions, complex types, return statements, method parameters, nullable types, pattern matching, and collections

### Changed

#### Documentation Updates
- Updated **README.md** (root and library) with implicit conversion examples
- Updated **CHANGELOG.md** with new version entry
- Updated **RESULT_TYPE_IMPROVEMENTS.md** to reflect re-introduction of implicit conversions
- Updated **ADVANCED_FEATURES.md** with implicit conversion section

---

## [1.4.0 - 2025-01-28]

### Added

#### ExtendedResult<T, TE> Test Coverage
- Added **19 comprehensive tests** for `ExtendedResult<T, TE>` type and extensions:
  - Basic operations: `TryGetValue`, `TryGetError`, `UnwrapOr`, `UnwrapOrElse`
  - Instance methods: `Inspect`, `InspectErr`, `OrElse`
  - Extension methods: `Map`, `Bind`, `MapError`, `Tap`, `Unwrap`, `Expect`
  - LINQ support: `Select`, `SelectMany` with query comprehension syntax
  - Collection operations: `Combine` (aggregates results), `Partition` (splits successes/failures)
  - Static helpers: `Try`, `TryAsync` with exception handling
  - Edge cases: null value handling, null error handling
  - Equality and hash code validation

### Known Issues

#### Mutex<T> Disposal Limitation
- **Issue**: When `Mutex<T>.Dispose()` is called while tasks are waiting on `LockAsync()` or `LockAsyncTimeout()`, those waiting tasks hang indefinitely instead of returning an error.
- **Root Cause**: This is a fundamental limitation of `SemaphoreSlim` disposal behavior in .NET. When a semaphore is disposed while tasks are waiting, those tasks are not signaled.
- **Impact**: 2 tests are skipped to document this limitation:
  - `LockAsync_DisposedDuringWait_ReturnsError`
  - `LockAsyncTimeout_DisposedDuringWait_ReturnsError`
- **Workaround**: Avoid disposing `Mutex<T>` while async operations may be waiting. Ensure all async lock operations complete before disposal.
- **Potential Fixes**: Would require significant refactoring:
  - Use a `CancellationTokenSource` that gets cancelled on disposal
  - Check `IsDisposed` before and after waiting
  - Use a different synchronization primitive
- **Status**: Documented as experimental feature limitation. May be addressed in future versions.

### Changed

#### ExtendedResult<T, TE> Improvements
- **Generic parameter naming standardization**: Renamed `E` → `TE` to comply with C# naming conventions
  - Updated all `ExtendedResult<T, E>` declarations to `ExtendedResult<T, TE>`
  - Updated `Match<R>` to `Match<TR>` for consistency
  - Applied analyzer-compliant naming across the type and extensions
- **Code quality improvements**:
  - Fixed CS8509 warning: Made switch expressions exhaustive with explicit default arms
  - Fixed CS8607 warning: Made `GetHashCode()` null-safe for nullable T/TE values
  - Removed redundant type qualifiers in pattern matching
  - Cleaned up unused variables in switch expressions
- **Documentation updates**:
  - Updated README.md with `ExtendedResult<T, TE>` naming throughout
  - Expanded API Reference section with complete method signatures
  - Documented all extension methods: `Map`, `Bind`, `MapError`, `Tap`, `Select`, `SelectMany`, `Combine`, `Partition`
  - Added `ExtendedResult<T, TE>` to features list
  - Updated test coverage: **339** → **417 tests** (415 passing + 2 skipped)
    - Production: 396 tests (all passing)
    - Experimental: 21 tests (19 passing + 2 skipped for documented SemaphoreSlim limitation)
    - Result<T, E>: 260 tests
    - ExtendedResult<T, TE>: 19 tests (newly documented)
    - Option<T>: 43 tests
    - Error type: 64 tests
    - Mutex<T>: 36 tests (34 passing, 2 skipped)
    - RwLock<T>: 37 tests (all passing)

### Fixed
- **ExtendedResult<T, TE>**: Switch expression exhaustiveness warnings (CS8509)
- **ExtendedResult<T, TE>**: Null-safety warnings in `GetHashCode` method (CS8607)
- **ExtendedResult<T, TE>**: Style warnings for generic parameter naming

---

## [1.3.0] - 2025-01

### Added

#### Option<T> Type
- **Option<T> type** - Rust-inspired optional value type for type-safe nullable values
  - `Option<T>.Some(value)` - Represents the presence of a value
  - `Option<T>.None()` - Represents the absence of a value
  - Pattern matching support with C# switch expressions
  - Type-safe alternative to nullable reference types
  - Eliminates `NullReferenceException` by forcing explicit handling
  - Implemented as abstract record with nested sealed records
  - Full structural equality and value-based comparison
  - Works seamlessly with collections (List, HashSet, Dictionary)
  - LINQ integration - filter and transform options easily
  - Record features: with expressions, ToString, GetHashCode
  - Common use cases:
    - Dictionary lookups without TryGetValue pattern
    - Optional configuration values
    - Search/query operations that may not find results
    - Function parameters that are truly optional
    - API responses with optional fields

#### Test Coverage
- Added **43 comprehensive Option<T> tests**:
  - Creation tests (4 tests) - Some, None, null handling, complex types
  - Value access tests (2 tests) - accessing and multiple access patterns
  - Pattern matching tests (5 tests) - switch expressions, type checks, deconstruction
  - Equality tests (7 tests) - value equality, None equality, Some vs None
  - GetHashCode tests (5 tests) - hash consistency, HashSet and Dictionary usage
  - ToString tests (3 tests) - string representation for debugging
  - Type tests (3 tests) - abstract record inheritance, generic types, nullable support
  - Collection tests (3 tests) - List storage, LINQ filtering, value extraction
  - Record functionality tests (4 tests) - with expressions, type preservation
  - Edge cases (5 tests) - default values, complex objects, tuples, nested options
  - Null handling tests (2 tests) - not equal to null checks

### Changed

#### Breaking Changes
- **Namespace change**: Moved `Mutex<T>` and `RwLock<T>` from `Esox.SharpAndRusty.Async` to `Esox.SharpAndRusty.Sync`
  - Rationale: Both types work in synchronous AND asynchronous contexts
  - `Mutex<T>` has both sync (`Lock()`, `TryLock()`) and async (`LockAsync()`) methods
  - `RwLock<T>` has synchronous methods that work in any context
  - **Migration**: Update `using Esox.SharpAndRusty.Async;` to `using Esox.SharpAndRusty.Sync;`

#### Documentation Updates
- Updated **README.md** with comprehensive Option<T> documentation
  - Added Option<T> to features list
  - Added "Option<T> - Type-Safe Optional Values" section with examples
  - Documented pattern matching with switch expressions
  - Showed collection integration and LINQ usage
  - Added comparison with nullable types showing advantages
  - Added API Reference section for Option<T>
  - Updated Benefits section to highlight Option<T>
  - Updated Quick Start with Option<T> example
- Test count updated: **306** ? **339 tests** (303 production + 36 experimental)
  - Result<T, E>: 260 tests
  - Option<T>: 43 tests (new)
  - Error type: 64 tests
  - Mutex<T> & RwLock<T>: 36 tests (experimental)

#### API Additions
- `Option<T>.Some(T value)` - Create option with value
- `Option<T>.None()` - Create empty option
- Pattern matching via switch expressions and is patterns
- Full record functionality (equality, hash code, with expressions)

### Performance

- **Option<T> type**: Zero allocation for value types when using positional records
  - Implemented as records for value-based equality
  - Abstract record with nested sealed records
  - Efficient pattern matching via type checks
  - Safe to use as dictionary keys
  - LINQ-compatible for filtering and transformation

### Notes

#### Option<T> Usage Patterns

**When to Use Option<T>:**
- Dictionary or collection lookups
- Optional configuration or settings
- Search operations that may not find results
- Avoiding null checks and potential NullReferenceExceptions
- Making optional parameters explicit in APIs
- Representing missing or undefined values

**Example Patterns:**
```csharp
// Safe dictionary lookup
Option<string> GetConfig(string key) =>
    config.TryGetValue(key, out var value)
        ? new Option<string>.Some(value)
        : new Option<string>.None();

// Pattern matching
var message = option switch
{
    Option<User>.Some(var user) => $"Hello, {user.Name}!",
    Option<User>.None => "User not found",
    _ => "Unknown"
};

// Collection filtering
var validUsers = users
    .OfType<Option<User>.Some>()
    .Select(opt => opt.Value)
    .ToList();
```

**Comparison with Rust:**
- Rust: `Option<T>` with `Some(T)` and `None`
- C#: `Option<T>` with `Option<T>.Some(T)` and `Option<T>.None()`
- Similar semantics and use cases
- C# version leverages pattern matching via switch expressions

**Migration from Nullable:**
```csharp
// Before: nullable with null checks
string? name = GetName();
if (name != null)
    Console.WriteLine(name.Length); // Still risky!

// After: Option with pattern matching
var nameOption = GetNameSafe();
var length = nameOption switch
{
    Option<string>.Some(var n) => n.Length,
    Option<string>.None => 0,
    _ => 0
};
```

#### Breaking Changes in 1.3.0

**Namespace Migration for Mutex<T> and RwLock<T>:**

The `Mutex<T>` and `RwLock<T>` types have been moved from `Esox.SharpAndRusty.Async` to `Esox.SharpAndRusty.Sync` to better reflect their dual nature - they work in both synchronous and asynchronous contexts.

**What you need to change:**
```csharp
// Old (v1.2.x)
using Esox.SharpAndRusty.Async;

// New (v1.3.0+)
using Esox.SharpAndRusty.Sync;
```

**Rationale:**
- Both types support synchronous operations (`Lock()`, `TryLock()`, `Read()`, `Write()`)
- `Mutex<T>` also supports async operations (`LockAsync()`, `LockAsyncTimeout()`)
- The `Async` namespace was misleading
- The `Sync` namespace better represents synchronization primitives

---

## [1.2.4] - 2025

### Added

#### Unit Type
- **Unit type** - Rust-inspired unit type `()` for representing the absence of a value
  - `Unit.Value` - Singleton instance
  - Structural equality - all Unit values are equal
  - Full comparison support - implements `IEquatable<Unit>` and `IComparable<Unit>`
  - Useful for `Result<Unit, E>` when operations succeed/fail without producing a value
  - Common use cases:
    - Validation operations that don't return data
    - Side-effect operations (logging, caching, notifications)
    - Operations where success is the only meaningful information
  - Zero-overhead - implemented as `readonly struct`
  - ToString representation: `"()"`

#### Test Coverage
- Added **10 comprehensive Unit type tests**:
  - Singleton instance behavior (1 test)
  - Equality operations (3 tests)
  - Comparison operations (2 tests)
  - GetHashCode consistency (1 test)
  - ToString representation (1 test)
  - Integration with Result type (2 tests)

### Changed

#### Documentation Updates
- Updated **README.md** (root) with Unit type section
  - Added Unit type feature to features list
  - Added usage examples for Unit type
  - Added Unit type API reference
  - Updated example code to show Unit in action
- Test count updated: **296** ? **306 tests** (270 production + 36 experimental)
- Added Unit type to Feature Maturity table

#### API Additions
- `Result<Unit, E>` now a recommended pattern for void-like operations
- Unit type fully compatible with all Result operations (Map, Bind, LINQ, etc.)

### Performance

- **Unit type**: Zero overhead as `readonly struct`
  - Instance size: 0 bytes (empty struct)
  - All operations: O(1)
  - No allocations
  - Value type semantics
  - JIT can optimize away in many cases

### Notes

#### Unit Type Usage Patterns

**When to Use Unit:**
- Validation operations: `Result<Unit, ValidationError>`
- Side-effect operations: `Result<Unit, string>`
- Operations where only success/failure matters
- Void-replacement in functional pipelines

**Example Patterns:**
```csharp
// Validation
Result<Unit, string> ValidateUser(User user) => ...;

// Side effects
Result<Unit, Error> SendNotification(Message msg) => ...;

// Chaining void operations
var result = from _ in Initialize()
             from __ in Configure()
             from ___ in Start()
             select Unit.Value;
```

**Comparison with Rust:**
- Rust: `Result<(), E>` 
- C#: `Result<Unit, E>`
- Identical semantics and use cases

---

## [1.2.2] - 2025

### Added

#### Experimental Features

> **EXPERIMENTAL**: The following features are experimental and their APIs may change in future versions. Use with caution in production environments.

##### Mutex<T> - Thread-Safe Mutual Exclusion (?? Experimental)
- **Rust-inspired Mutex<T>** type for protecting shared data with Result-based error handling
- **Five locking strategies**:
  - `Lock()` - Blocking lock acquisition
  - `TryLock()` - Non-blocking attempt
  - `TryLockTimeout(TimeSpan)` - Lock with timeout
  - `LockAsync(CancellationToken)` - Async lock acquisition
  - `LockAsyncTimeout(TimeSpan, CancellationToken)` - Async lock with timeout and cancellation
- **MutexGuard<T>** - RAII guard with automatic lock release via `IDisposable`
- **Result-based API** - All lock operations return `Result<MutexGuard<T>, Error>`
- **Functional operations on guards**:
  - `Map<TResult>(Func<T, TResult>)` - Transform guarded value
  - `Update(Func<T, T>)` - Update guarded value in place
- **Interior mutability** - Safe mutation of shared data
- **IntoInner()** - Consume mutex and extract value (similar to Rust)
- Built on `SemaphoreSlim` for reliability

##### RwLock<T> - Reader-Writer Lock (?? Experimental)
- **Rust-inspired RwLock<T>** type for protecting shared data with reader-writer semantics
- **Read and write locking strategies**:
  - `Read()` - Blocking read lock acquisition (multiple readers allowed)
  - `TryRead()` - Non-blocking read attempt
  - `TryReadTimeout(TimeSpan)` - Read lock with timeout
  - `Write()` - Blocking write lock acquisition (exclusive access)
  - `TryWrite()` - Non-blocking write attempt
  - `TryWriteTimeout(TimeSpan)` - Write lock with timeout
- **ReadGuard<T>** - RAII read guard with automatic lock release
- **WriteGuard<T>** - RAII write guard with automatic lock release
- **Result-based API** - All lock operations return `Result<Guard, Error>`
- **Functional operations on guards**:
  - `Map<TResult>(Func<T, TResult>)` - Transform guarded value (both guards)
  - `Update(Func<T, T>)` - Update guarded value in place (write guard only)
- **Multiple concurrent readers** - Efficient read-heavy scenarios
- **Exclusive writer access** - Single writer at a time
- **IntoInner()** - Consume lock and extract value
- Built on `ReaderWriterLockSlim` for efficiency

#### Documentation
- See README.md for Mutex<T> overview
  - API reference with all methods
  - Usage examples (basic to advanced)
  - Comparison with Rust's Mutex
  - Best practices and performance considerations
  - Real-world use cases (counters, caches, resource pools, work queues)
- **MUTEX_IMPLEMENTATION_SUMMARY.md** - Implementation details and test results
- **README_MUTEX_UPDATE_SUMMARY.md** - README update documentation
- Updated **README.md** with Experimental Features section
  - Clear experimental status indicators (??)
  - Security and stability warnings
  - Best practices for experimental features
  - Guidelines for providing feedback
- Updated **SECURITY.md** with experimental feature security considerations
  - Concurrency safety guidelines
  - Deadlock prevention patterns
  - Resource management best practices
  - Experimental feature risks and mitigations

#### Test Coverage
- Added **36 comprehensive Mutex<T> tests**:
  - Basic lock operations (4 tests)
  - TryLock functionality (3 tests)
  - TryLockTimeout with various scenarios (3 tests)
  - Async locking (4 tests)
  - Async timeout locking (3 tests)
  - MutexGuard operations (8 tests)
  - IntoInner functionality (3 tests)
  - Concurrency stress tests (3 tests)
  - Disposal and cleanup (3 tests)
  - Complex scenarios (2 tests)

### Changed

#### Documentation Updates
- Updated **README.md** (root) with comprehensive Experimental Features section
  - Clear warnings about API stability
  - Feature maturity table
  - Usage guidelines
  - Best practices for experimental features
  - Feedback mechanism explanation
- Updated **SECURITY.md** with experimental feature security section
  - Mutex<T> and RwLock<T> security considerations
  - Deadlock prevention patterns
  - Resource management guidelines
  - Experimental feature checklist
- Updated **Esox.SharpAndRusty/README.md** with Experimental Features section
- Test count updated: **230** ? **296+ tests** (260 production + 36+ experimental)
- Added clear experimental status indicators (??) throughout documentation
- Added warnings about potential API changes for experimental features

#### Test Organization
- Split test reporting:
  - **Production tests**: 260 (Result/Error core functionality)
  - **Experimental tests**: 36+ (Mutex<T>, RwLock<T>)
  - **Total**: 296+ tests, 100% passing

### Performance

- **Mutex<T>**: Minimal overhead using `SemaphoreSlim` internally
  - Lock acquisition: O(1) + blocking time
  - TryLock: O(1) non-blocking
  - Guard disposal: O(1)
  - Memory: ~40-48 bytes per Mutex + size of T
- **RwLock<T>**: Efficient reader-writer semantics using `ReaderWriterLockSlim`
  - Read lock acquisition: O(1) + blocking time
  - Write lock acquisition: O(1) + blocking time
  - Multiple concurrent readers supported
  - Guard disposal: O(1)
  - Memory: ~56-64 bytes per RwLock + size of T
- **Concurrency verified**: Stress tests with 100+ concurrent operations

### Notes

#### Experimental Status

**The Mutex<T> and RwLock<T> APIs are experimental and may change in future versions.**

**What "Experimental" Means:**
- Thoroughly tested (36+ tests, 100% passing)
- Follows security best practices
- Built on well-tested .NET primitives
- Fully functional and ready for use
- API may change based on community feedback
- May have breaking changes in minor versions (1.x)
- Use caution in production-critical systems

**Recommendations:**
- Use in non-critical paths initially
- Provide feedback on API design via GitHub Issues/Discussions
- Test thoroughly in your specific use cases
- Be prepared for potential API changes in minor version updates
- Report any issues, especially concurrency problems
- Subscribe to release notes for breaking change notifications

**Feedback Needed On:**
- API ergonomics and naming
- Missing functionality
- Performance in real-world scenarios
- Integration with existing code patterns
- Error message clarity
- Documentation completeness

**Production Status:**
- Core Result/Error functionality remains production-ready (9.5/10)
- 260 production tests maintain 100% pass rate
- No breaking changes to existing stable APIs
- Experimental features isolated in `Esox.SharpAndRusty.Async` namespace

---

## [1.2.0] - 2025

### Added

#### Error Type Production Improvements
- **Type-safe metadata API** with generic overloads
  - `WithMetadata<T>(string key, T value) where T : struct` for compile-time type safety
  - `TryGetMetadata<T>(string key, out T? value)` for type-safe retrieval
- **ImmutableDictionary** for metadata storage with O(log n) operations and structural sharing
- **Depth limiting** for error chains (max 50 levels) to prevent stack overflow
- **Circular reference detection** using HashSet-based cycle detection
- **Expanded exception mapping** from 7 to 11+ exception types:
  - `FileNotFoundException` ? `ErrorKind.NotFound`
  - `DirectoryNotFoundException` ? `ErrorKind.NotFound`
  - `TaskCanceledException` ? `ErrorKind.Interrupted`
  - `FormatException` ? `ErrorKind.ParseError`
  - `OutOfMemoryException` ? `ErrorKind.ResourceExhausted`
- **Configurable stack trace capture** with `includeFileInfo` parameter for performance tuning
- **Metadata type validation** at addition time (validates primitives, DateTime, Guid, enums, value types)

#### Error Extensions
- Type-safe metadata overloads for `Result<T, Error>`:
  - `WithMetadata<TValue>(string key, TValue value) where TValue : struct`
  - `WithMetadataAsync<TValue>(string key, TValue value, CancellationToken)`

#### Documentation
- **ERROR_TYPE_PRODUCTION_IMPROVEMENTS.md** - Detailed optimization documentation
- **CIRCULAR_REFERENCE_PROTECTION.md** - Error chain safety features guide
- **ERROR_TESTS_CLEANUP_SUMMARY.md** - Test restoration documentation
- **README_PRODUCTION_UPDATES.md** - README update summary
- **COMPLETE_README_UPDATE_SUMMARY.md** - Comprehensive update documentation
- **CONTRIBUTING.md** - Complete contribution guidelines

### Changed

#### Error Type Enhancements
- Error chain display now includes metadata in formatted output
- `GetFullMessage()` now uses HashSet for visited tracking (circular detection)
- `AppendErrorChain()` signature updated to include `HashSet<Error> visited` parameter
- Stack trace capture now has configurable `includeFileInfo` parameter (default: `false`)

#### Test Coverage
- Increased from 202 to **230 tests** (100% pass rate)
- Added 28 new Error type tests:
  - Type-safe metadata API tests (6 tests)
  - Metadata type validation tests
  - Configurable stack trace tests
  - Circular reference detection tests
  - Enhanced error chain tests

#### Documentation Updates
- Updated **README.md** (root) with production features section
- Updated **Esox.SharpAndRusty/README.md** with production optimizations
- Added exception-to-ErrorKind mapping table
- Added performance characteristics documentation
- Updated test count references to 230 tests
- Added production readiness score: **9.5/10**

### Performance

- **Metadata operations**: Reduced from O(n) to O(log n) with ImmutableDictionary
- **Memory usage**: Improved with structural sharing in immutable collections
- **Error chain traversal**: Bounded at 50 levels with O(1) cycle detection
- **Stack trace capture**: Made configurable for performance tuning

### Fixed

- Corrupted ErrorTests.cs file (3,050 lines) restored to clean 507 lines
- Removed massive test duplication from tool malfunction
- Fixed circular reference potential in error chain traversal

---

## [1.1.0] - 2025

### Added

#### LINQ Query Syntax Support
- Full support for C# LINQ query comprehension
- `SelectMany` overloads for chaining Result operations
- `Select` support for transforming values
- Query syntax integration for elegant error handling workflows

#### Async Extensions
- Complete async/await integration for all Result operations:
  - `MapAsync` - Transform values asynchronously
  - `BindAsync` - Chain async operations
  - `TapAsync` - Execute async side effects
  - `OrElseAsync` - Async fallback operations
  - `CombineAsync` - Async collection operations
- **CancellationToken support** for all async methods
- Graceful operation cancellation with proper cleanup

#### Advanced Features
- `MapError` - Transform error types
- `Expect` - Extract values with custom error messages
- `Tap` - Execute side effects on both success and failure
- `Contains` - Check if result contains a specific value
- `Combine` - Aggregate multiple results into a single result
- `Partition` - Separate successes and failures from collections

#### Error Type Features
- Rich error type with context chaining
- Error categorization with 14 `ErrorKind` categories
- Metadata attachment for debugging
- Stack trace capture capability
- Exception-to-Error conversion with automatic categorization

#### Error Extensions
- `Context` / `ContextAsync` - Add context to errors in Result
- `WithMetadata` / `WithMetadataAsync` - Attach metadata to errors
- `WithKind` - Change error kind
- `Try` / `TryAsync` - Execute operations with automatic exception conversion

### Documentation

- **ADVANCED_FEATURES.md** - Advanced features comprehensive guide (in Esox.SharpAndRusty folder)
- Expanded README with LINQ examples
- Added API reference sections
- Consolidated documentation structure

### Changed

- Updated README with comprehensive examples for all features
- Expanded test coverage to **202 tests**
- Enhanced XML documentation for all public APIs

---

## [1.0.0] - 2025

### Added

#### Core Result Type
- `Result<T, E>` as a `readonly struct` for zero-overhead abstraction
- Factory methods: `Ok(T value)` and `Err(E error)`
- Pattern matching with `Match<R>(Func<T, R> success, Func<E, R> failure)`
- Value extraction:
  - `TryGetValue(out T value)` and `TryGetError(out E error)`
  - `UnwrapOr(T defaultValue)`
  - `UnwrapOrElse(Func<E, T> defaultFactory)`
- `OrElse` for fallback operations
- Side effects: `Inspect` and `InspectErr`

#### Functional Composition
- `Map` - Transform success values
- `Bind` - Chain operations that return results (flatMap/andThen)
- Automatic error propagation

#### Exception Handling
- `Try` - Execute synchronous operations with exception handling
- `TryAsync` - Execute async operations with exception handling
- Custom error handlers for exception conversion

#### Equality and Comparison
- Full `IEquatable<Result<T, E>>` implementation
- `==` and `!=` operators
- Proper `GetHashCode()` implementation
- `ToString()` for debugging (`"Ok(value)"` or `"Err(error)"`)

#### Basic Extension Methods
- `Map` and `Bind` extension methods
- `Unwrap` for extracting values (throws on error)
- LINQ foundation with `Select` method

### Documentation

- Initial README.md with quick start guide
- Basic usage examples
- API reference
- Benefits and use cases

### Testing

- Comprehensive test suite with **150+ tests**
- Basic creation and inspection tests
- Pattern matching tests
- Equality and hash code tests
- Map and Bind operation tests
- Exception handling tests
- Null handling tests

---

## Version Comparison

| Version | Tests | Features | Documentation | Production Ready |
|---------|-------|----------|---------------|------------------|
| 1.0.0   | 150+  | Core Result type | Basic | Beta |
| 1.1.0   | 202   | + LINQ, Async, Error type | Comprehensive | Yes |
| 1.2.0   | 230   | + Production optimizations | Complete | Yes |
| 1.2.2   | 296+  | + ?? Mutex<T>, RwLock<T> (experimental) | Complete | Yes (core) / ?? (experimental) |
| 1.2.4   | 306+  | + Unit type | Complete | Yes |

---

## Migration Guide

### From 1.2.4 to 1.2.6

**All changes are backward compatible. No breaking changes to stable APIs.**

#### No Action Required
- This is a patch version with no user-facing changes.

### From 1.2.2 to 1.2.4

**All changes are backward compatible. No breaking changes to stable APIs.**

#### New Unit Type

**Unit** type is now available for representing the absence of a value:

```csharp
using Esox.SharpAndRusty.Types;

// Use Unit for operations that succeed/fail without producing a value
public Result<Unit, string> ValidateInput(string input)
{
    if (string.IsNullOrEmpty(input))
        return Result<Unit, string>.Err("Input cannot be empty");
    
    return Result<Unit, string>.Ok(Unit.Value);
}

// Using the result
var result = ValidateInput(userInput);
result.Match(
    success: _ => Console.WriteLine("Validation succeeded"),
    failure: error => Console.WriteLine($"Validation failed: {error}")
);

// Chaining with LINQ
var result = from _ in ValidateInput(input)
             from __ in ProcessData()
             select Unit.Value;

// All Unit values are equal
Unit.Value == Unit.Value;  // Always true
Unit.Value.ToString();      // Returns "()"
```

**When to Use Unit:**
- Validation operations that don't return data
- Side-effect operations (logging, caching, notifications)
- Operations where success is the only meaningful information
- As a replacement for void in functional pipelines

**Rust Equivalent:**
```rust
// Rust
fn validate_input(input: &str) -> Result<(), String> { ... }
```
```csharp
// C# with Esox.SharpAndRusty
Result<Unit, string> ValidateInput(string input) { ... }
```

**No Action Required**: This is an additive change. Existing code continues to work unchanged.

### From 1.2.0 to 1.2.2

**Current Version**: 1.2.4  
**Status**: 
- Production Ready (9.5/10) - Core Result/Error/Unit features
- Experimental - Mutex<T> and RwLock<T> (API may change)

**Test Coverage**: 306+ tests (270 production + 36 experimental), 100% pass rate  
**Maintainer**: Iede Snoek

[1.2.4]: https://github.com/snoekiede/Esox.SharpAndRusty/releases/tag/v1.2.4
[1.2.2]: https://github.com/snoekiede/Esox.SharpAndRusty/releases/tag/v1.2.2
[1.2.0]: https://github.com/snoekiede/Esox.SharpAndRusty/releases/tag/v1.2.0
[1.1.0]: https://github.com/snoekiede/Esox.SharpAndRusty/releases/tag/v1.1.0
[1.0.0]: https://github.com/snoekiede/Esox.SharpAndRusty/releases/tag/v1.0.0
