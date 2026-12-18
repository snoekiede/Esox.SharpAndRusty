using System.ComponentModel.DataAnnotations;
using Esox.SharpAndRusty.EntityFrameworkCore.Extensions;
using Esox.SharpAndRusty.EntityFrameworkCore.Types;
using Esox.SharpAndRusty.Extensions;
using Esox.SharpAndRusty.Types;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Esox.SharpAndRusty.Tests.Extensions;

public class EntityFrameworkCoreExtensionsTests
{
    [Fact]
    public async Task FirstOrNoneAsync_WhenMissing_ReturnsNone()
    {
        await using var context = CreateContext();

        var result = await context.Users.Where(x => x.Id == 999).FirstOrNoneAsync();

        Assert.IsType<Option<TestUser>.None>(result);
    }

    [Fact]
    public async Task FirstOrNoneAsync_WhenFound_ReturnsSome()
    {
        await using var context = CreateContext();

        var result = await context.Users.Where(x => x.Email == "alice@example.com").FirstOrNoneAsync();

        var some = Assert.IsType<Option<TestUser>.Some>(result);
        Assert.Equal("alice@example.com", some.Value.Email);
    }

    [Fact]
    public async Task SingleOrNoneAsync_WhenMissing_ReturnsNone()
    {
        await using var context = CreateContext();

        var result = await context.Users.Where(x => x.Email == "missing@example.com").SingleOrNoneAsync();

        Assert.IsType<Option<TestUser>.None>(result);
    }

    [Fact]
    public async Task SingleOrNoneAsync_WhenFound_ReturnsSome()
    {
        await using var context = CreateContext();

        var result = await context.Users.Where(x => x.Id == 1).SingleOrNoneAsync();

        var some = Assert.IsType<Option<TestUser>.Some>(result);
        Assert.Equal(1, some.Value.Id);
    }

    [Fact]
    public async Task FindOrNoneAsync_FindsTrackedAndUntrackedEntitiesAndMissingKeys()
    {
        await using var context = CreateContext();
        var tracked = context.Users.Local.Single(user => user.Id == 1);
        var found = Assert.IsType<Option<TestUser>.Some>(await context.Users.FindOrNoneAsync(1));
        Assert.Same(tracked, found.Value);
        context.ChangeTracker.Clear();
        found = Assert.IsType<Option<TestUser>.Some>(await context.Users.FindOrNoneAsync(1, CancellationToken.None));
        Assert.Equal("alice@example.com", found.Value.Email);
        Assert.IsType<Option<TestUser>.None>(await context.Users.FindOrNoneAsync(999));
        Assert.IsType<Option<TestUser>.None>(await context.Users.FindOrNoneAsync((object?)null));
    }

    [Fact]
    public async Task FindOrNoneAsync_HandlesCompositeKeysAndEfValidation()
    {
        await using var context = CreateContext();
        context.CompositeEntities.Add(new CompositeEntity { TenantId = 7, Id = 9 });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var found = Assert.IsType<Option<CompositeEntity>.Some>(
            await context.CompositeEntities.FindOrNoneAsync(new object?[] { 7, 9 }, CancellationToken.None));
        Assert.Equal(7, found.Value.TenantId);
        Assert.Equal(9, found.Value.Id);
        Assert.IsType<Option<CompositeEntity>.None>(await context.CompositeEntities.FindOrNoneAsync(new object?[] { 7, 10 }));
        await Assert.ThrowsAsync<ArgumentException>(() => context.CompositeEntities.FindOrNoneAsync(new object?[] { 7 }));
    }

    [Fact]
    public async Task FindOrNoneAsync_ForwardsCancellationToEfCore()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateSqliteContext(connection);
        await context.Database.EnsureCreatedAsync();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => context.Users.FindOrNoneAsync(1, cancellation.Token));
    }

    [Fact]
    public async Task OptionHelpers_GuardNullArguments()
    {
        IQueryable<TestUser> query = null!;
        DbSet<TestUser> set = null!;
        Assert.Equal("query", (await Assert.ThrowsAsync<ArgumentNullException>(() => query.FirstOrNoneAsync(x => x.Id == 1))).ParamName);
        Assert.Equal("query", (await Assert.ThrowsAsync<ArgumentNullException>(() => query.SingleOrNoneAsync(x => x.Id == 1))).ParamName);
        Assert.Equal("set", (await Assert.ThrowsAsync<ArgumentNullException>(() => set.FindOrNoneAsync(1))).ParamName);
        await using var context = CreateContext();
        Assert.Equal("keyValues", (await Assert.ThrowsAsync<ArgumentNullException>(() =>
            context.Users.FindOrNoneAsync((object?[])null!))).ParamName);
        Assert.Equal("predicate", (await Assert.ThrowsAsync<ArgumentNullException>(() =>
            context.Users.FirstOrNoneAsync(null!))).ParamName);
        Assert.Equal("predicate", (await Assert.ThrowsAsync<ArgumentNullException>(() =>
            context.Users.SingleOrNoneAsync(null!))).ParamName);
    }

    [Fact]
    public async Task ExecuteSafeAsync_InfersConcreteContextForBothOverloads()
    {
        await using var context = CreateContext();
        using var cancellation = new CancellationTokenSource();
        var withToken = await context.ExecuteSafeAsync((ctx, ct) => ctx.Users.CountAsync(ct), cancellation.Token);
        var withoutToken = await context.ExecuteSafeAsync(ctx => ctx.Users.CountAsync(), cancellation.Token);
        Assert.True(withToken.TryGetValue(out var first));
        Assert.True(withoutToken.TryGetValue(out var second));
        Assert.Equal(2, first);
        Assert.Equal(2, second);
    }

    [Fact]
    public async Task ExecuteSafeAsync_TypedOverloadsPreserveCancellationAndErrorMapping()
    {
        await using var context = CreateContext();
        using var cancellation = new CancellationTokenSource();
        var received = CancellationToken.None;
        var error = await context.ExecuteSafeAsync((ctx, ct) =>
        {
            received = ct;
            return Task.FromException<int>(new TimeoutException(ctx.Users.EntityType.Name));
        }, cancellation.Token);
        Assert.Equal(cancellation.Token, received);
        Assert.True(error.TryGetError(out var dbError));
        Assert.Equal(DbErrorKind.Timeout, dbError.Kind);
        cancellation.Cancel();
        var called = false;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => context.ExecuteSafeAsync(ctx =>
        {
            called = true;
            return ctx.Users.CountAsync();
        }, cancellation.Token));
        Assert.False(called);
    }

    [Fact]
    public async Task ExecuteSafeAsync_BaseContextOverloadsRemainUsable()
    {
        await using DbContext context = CreateContext();
        var result = await context.ExecuteSafeAsync((ctx, ct) => ctx.Set<TestUser>().CountAsync(ct));
        Assert.True(result.TryGetValue(out var count));
        Assert.Equal(2, count);
    }

    [Fact]
    public async Task ExecuteSafeAsync_WhenSuccessful_ReturnsOk()
    {
        await using var context = CreateContext();

        var result = await context.ExecuteSafeAsync(async (ctx, ct) =>
        {
            await Task.Delay(1, ct);
            return await ctx.Set<TestUser>().CountAsync(ct);
        });

        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var count));
        Assert.Equal(2, count);
    }

    [Fact]
    public async Task ExecuteSafeAsync_WhenConstraintLikeUpdateError_ReturnsConstraintViolation()
    {
        await using var context = CreateContext();

        var result = await context.ExecuteSafeAsync<int>((_, _) =>
            throw new DbUpdateException("UNIQUE constraint failed: Users.Email", new Exception("duplicate")));

        Assert.True(result.IsFailure);
        Assert.True(result.TryGetError(out var error));
        Assert.Equal(DbErrorKind.ConstraintViolation, error.Kind);
        Assert.Contains("UNIQUE", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExecuteSafeAsync_ErrorCanBeMappedIntoCoreResult()
    {
        await using var context = CreateContext();
        var result = (await context.ExecuteSafeAsync<int>((_, _) => throw new TimeoutException("timed out")))
            .MapError(error => error.ToError());
        Assert.True(result.TryGetError(out var error));
        Assert.NotNull(error);
        Assert.Equal(ErrorKind.Timeout, error.Kind);
        Assert.True(error.TryGetMetadata("IsTransient", out bool transient));
        Assert.True(transient);
    }

    [Fact]
    public async Task ExecuteSafeAsync_WhenProviderReportsSqlState_ReturnsClassifiedError()
    {
        await using var context = CreateContext();
        var exception = new SqlStateException();
        var result = await context.ExecuteSafeAsync<int>((_, _) => throw exception);
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetError(out var error));
        Assert.Equal(DbErrorKind.ConcurrencyConflict, error.Kind);
        Assert.True(error.IsTransient);
        Assert.Same(exception, error.Exception);
    }

    private sealed class SqlStateException : System.Data.Common.DbException
    {
        public override string SqlState => "40001";
    }

    [Fact]
    public async Task ExecuteSafeAsync_WhenConcurrencyException_ReturnsConcurrencyConflict()
    {
        await using var context = CreateContext();

        var result = await context.ExecuteSafeAsync<int>((_, _) =>
            throw new DbUpdateConcurrencyException("row version mismatch"));

        Assert.True(result.IsFailure);
        Assert.True(result.TryGetError(out var error));
        Assert.Equal(DbErrorKind.ConcurrencyConflict, error.Kind);
    }

    [Fact]
    public async Task SaveChangesSafeAsync_WhenSuccessful_ReturnsAffectedRows()
    {
        await using var context = CreateContext();
        context.Users.Add(new TestUser { Id = 3, Email = "carol@example.com" });

        var result = await context.SaveChangesSafeAsync();

        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var affectedRows));
        Assert.Equal(1, affectedRows);
    }

    [Fact]
    public async Task ExecuteSafeAsync_WhenCancelled_PropagatesCancellation()
    {
        await using var context = CreateContext();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var invoked = false;

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => context.ExecuteSafeAsync<int>(
            (_, _) => { invoked = true; return Task.FromResult(1); }, cancellation.Token));

        Assert.Equal(cancellation.Token, exception.CancellationToken);
        Assert.False(invoked);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => context.SaveChangesSafeAsync(cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => context.ExecuteSafeAsync<int>(
            _ => Task.FromResult(1), cancellation.Token));
    }

    [Fact]
    public async Task ExecuteSafeAsync_WhenDelegateCancels_PropagatesOriginalException()
    {
        await using var context = CreateContext();
        var cancellation = new OperationCanceledException("delegate cancelled");
        var exception = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            context.ExecuteSafeAsync<int>((_, _) => throw cancellation));
        Assert.Same(cancellation, exception);
        exception = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            context.ExecuteSafeAsync<int>(_ => Task.FromException<int>(cancellation)));
        Assert.Same(cancellation, exception);
    }

    [Fact]
    public async Task ExecuteSafeAsync_WhenDelegateHasProgrammingError_PropagatesException()
    {
        await using var context = CreateContext();
        var argumentError = new ArgumentException("bad argument");
        var nullError = new NullReferenceException("bad reference");
        Assert.Same(argumentError, await Assert.ThrowsAsync<ArgumentException>(() =>
            context.ExecuteSafeAsync<int>((_, _) => throw argumentError)));
        Assert.Same(nullError, await Assert.ThrowsAsync<NullReferenceException>(() =>
            context.ExecuteSafeAsync<int>(_ => Task.FromException<int>(nullError))));
    }

    [Fact]
    public async Task ExecuteSafeAsync_WhenTimeoutOccurs_ReturnsTransientTimeoutError()
    {
        await using var context = CreateContext();

        var result = await context.ExecuteSafeAsync<int>(
            (_, _) => throw new TimeoutException("The database operation timed out."));

        Assert.True(result.IsFailure);
        Assert.True(result.TryGetError(out var error));
        Assert.Equal(DbErrorKind.Timeout, error.Kind);
        Assert.True(error.IsTransient);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task ExecuteSafeAsync_InvalidOperationMapping_IsExplicitForEveryOverload(int overload)
    {
        await using var context = CreateContext();
        using var cts = new CancellationTokenSource();
        var exception = new InvalidOperationException("Configuration has not been initialized.");
        Task<int> Fail() => Task.FromException<int>(exception);

        Task<Result<int, DbError>> ExecuteDefault() => overload switch
        {
            0 => context.ExecuteSafeAsync<TestDbContext, int>(_ => Fail(), cts.Token),
            1 => context.ExecuteSafeAsync<TestDbContext, int>((_, _) => Fail(), cts.Token),
            2 => context.ExecuteSafeAsync<int>(_ => Fail(), cts.Token),
            _ => context.ExecuteSafeAsync<int>((_, _) => Fail(), cts.Token)
        };
        Task<Result<int, DbError>> ExecuteConfigured(bool map) => overload switch
        {
            0 => context.ExecuteSafeAsync<TestDbContext, int>(_ => Fail(), cts.Token, map),
            1 => context.ExecuteSafeAsync<TestDbContext, int>((_, _) => Fail(), cts.Token, map),
            2 => context.ExecuteSafeAsync<int>(_ => Fail(), cts.Token, map),
            _ => context.ExecuteSafeAsync<int>((_, _) => Fail(), cts.Token, map)
        };

        Assert.Same(exception, await Assert.ThrowsAsync<InvalidOperationException>(ExecuteDefault));
        Assert.Same(exception, await Assert.ThrowsAsync<InvalidOperationException>(() => ExecuteConfigured(false)));
        var result = await ExecuteConfigured(true);
        Assert.True(result.TryGetError(out var error));
        Assert.Equal(DbErrorKind.QueryFailure, error.Kind);
        Assert.Same(exception, error.Exception);

        cts.Cancel();
        var canceled = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ExecuteConfigured(true));
        Assert.Equal(cts.Token, canceled.CancellationToken);
    }

    [Fact]
    public async Task ExecuteSafeAsync_OptInPreservesCancellationAndOtherExceptions()
    {
        await using var context = CreateContext();
        using var cts = new CancellationTokenSource();
        var cancellation = new OperationCanceledException("cancelled by delegate");
        var argumentError = new ArgumentException("bad argument");
        var received = CancellationToken.None;

        var propagated = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            context.ExecuteSafeAsync<TestDbContext, int>((_, ct) =>
            {
                received = ct;
                throw cancellation;
            }, cts.Token, true));
        Assert.Same(cancellation, propagated);
        Assert.Equal(cts.Token, received);
        Assert.Same(argumentError, await Assert.ThrowsAsync<ArgumentException>(() =>
            context.ExecuteSafeAsync<TestDbContext, int>(_ => Task.FromException<int>(argumentError), cts.Token, true)));
    }

    [Fact]
    public async Task ExecuteSafeAsync_QueryTranslationFailure_PropagatesByDefaultAndCanBeMapped()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateSqliteContext(connection);
        await context.Database.EnsureCreatedAsync();

        Task<int> Query(SqliteTestDbContext ctx, CancellationToken ct) =>
            ctx.Users.CountAsync(user => IsSpecialEmail(user.Email), ct);

        await Assert.ThrowsAsync<InvalidOperationException>(() => context.ExecuteSafeAsync(Query));
        var result = await context.ExecuteSafeAsync(Query, CancellationToken.None, mapInvalidOperationExceptions: true);
        Assert.True(result.TryGetError(out var error));
        Assert.Equal(DbErrorKind.QueryFailure, error.Kind);
        Assert.IsType<InvalidOperationException>(error.Exception);
    }

    [Fact]
    public async Task SaveChangesSafeAsync_InvalidOperationFromUserOverride_Propagates()
    {
        var exception = new InvalidOperationException("Invalid application state");
        await using var context = new ThrowingSaveContext(exception);
        Assert.Same(exception, await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesSafeAsync()));
    }

    private static bool IsSpecialEmail(string email) => email.StartsWith("special", StringComparison.Ordinal);

    [Fact]
    public async Task SaveChangesSafeAsync_WhenSqliteConstraintFails_ReturnsConstraintViolation()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateSqliteContext(connection);
        await context.Database.EnsureCreatedAsync();

        context.Users.Add(new TestUser { Id = 1, Email = "duplicate@example.com" });
        Assert.True((await context.SaveChangesSafeAsync()).IsSuccess);

        context.Users.Add(new TestUser { Id = 2, Email = "duplicate@example.com" });
        var result = await context.SaveChangesSafeAsync();

        Assert.True(result.IsFailure);
        Assert.True(result.TryGetError(out var error));
        Assert.Equal(DbErrorKind.ConstraintViolation, error.Kind);
        var update = Assert.IsType<DbUpdateException>(error.Exception);
        Assert.IsType<SqliteException>(update.InnerException);
        Assert.Null(error.SqlErrorNumber);
    }

    [Fact]
    public async Task SingleOrNoneAsync_WithSqliteQueryTranslation_ReturnsMatchingEntity()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = CreateSqliteContext(connection);
        await context.Database.EnsureCreatedAsync();
        context.Users.Add(new TestUser { Id = 1, Email = "sqlite@example.com" });
        await context.SaveChangesAsync();

        var result = await context.Users
            .Where(user => user.Email.EndsWith("@example.com"))
            .SingleOrNoneAsync();

        var some = Assert.IsType<Option<TestUser>.Some>(result);
        Assert.Equal("sqlite@example.com", some.Value.Email);
    }

    private static TestDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        var context = new TestDbContext(options);
        context.Users.AddRange(
            new TestUser { Id = 1, Email = "alice@example.com" },
            new TestUser { Id = 2, Email = "bob@example.com" });
        context.SaveChanges();

        return context;
    }

    private static SqliteTestDbContext CreateSqliteContext(SqliteConnection connection)
    {
        var options = new DbContextOptionsBuilder<SqliteTestDbContext>()
            .UseSqlite(connection)
            .Options;

        return new SqliteTestDbContext(options);
    }

    private sealed class TestDbContext(DbContextOptions<TestDbContext> options) : DbContext(options)
    {
        public DbSet<TestUser> Users => Set<TestUser>();
        public DbSet<CompositeEntity> CompositeEntities => Set<CompositeEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder) =>
            modelBuilder.Entity<CompositeEntity>().HasKey(entity => new { entity.TenantId, entity.Id });
    }

    private sealed class CompositeEntity
    {
        public int TenantId { get; init; }
        public int Id { get; init; }
    }

    private sealed class ThrowingSaveContext(InvalidOperationException exception) : DbContext
    {
        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Task.FromException<int>(exception);
    }

    private sealed class SqliteTestDbContext(DbContextOptions<SqliteTestDbContext> options) : DbContext(options)
    {
        public DbSet<TestUser> Users => Set<TestUser>();

        protected override void OnModelCreating(ModelBuilder modelBuilder) =>
            modelBuilder.Entity<TestUser>().HasIndex(user => user.Email).IsUnique();
    }

    private sealed class TestUser
    {
        public int Id { get; init; }

        [MaxLength(320)]
        public string Email { get; init; } = string.Empty;
    }
}