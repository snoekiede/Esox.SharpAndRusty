using System.Collections.Immutable;
using Esox.SharpAndRusty.Extensions;
using Esox.SharpAndRusty.Types;

namespace Esox.SharpAndRusty.Tests.Types;

public class ValidationTests
{
    [Fact]
    public void UnionTypes_AreClosedToExternalSubclasses()
    {
        var types = new[]
        {
            typeof(Validation<int, string>), typeof(Option<int>),
            typeof(ExtendedResult<int, string>), typeof(Either<int, string>)
        };

        foreach (var type in types)
        {
            var ctors = type.GetConstructors(System.Reflection.BindingFlags.Instance
                                             | System.Reflection.BindingFlags.Public
                                             | System.Reflection.BindingFlags.NonPublic)
                .Where(c => c.IsPublic || c.IsFamily || c.IsFamilyOrAssembly);

            // Only the copy constructor generated for records may remain accessible to nested types
            Assert.DoesNotContain(ctors, c => c.GetParameters().Length == 0);
        }
    }

    [Fact]
    public void Invalid_WithEmptyErrors_Throws()
    {
        Assert.Throws<ArgumentException>(() => Validation<int, string>.Invalid(Array.Empty<string>()));
        Assert.Throws<ArgumentException>(() => new Validation<int, string>.Failure(ImmutableList<string>.Empty));
    }

    [Fact]
    public void Failure_WithEmptyErrors_ViaWith_Throws()
    {
        var failure = new Validation<int, string>.Failure("e");
        Assert.Throws<ArgumentException>(() => failure with { Errors = ImmutableList<string>.Empty });
    }

    [Fact]
    public void Valid_CreatesSuccessfulValidation()
    {
        // Arrange & Act
        var validation = Validation<int, string>.Valid(42);

        // Assert
        Assert.True(validation.IsSuccess);
        Assert.False(validation.IsFailure);
        Assert.True(validation.TryGetValue(out var value));
        Assert.Equal(42, value);
    }

    [Fact]
    public void Invalid_WithSingleError_CreatesFailedValidation()
    {
        // Arrange & Act
        var validation = Validation<int, string>.Invalid("error");

        // Assert
        Assert.False(validation.IsSuccess);
        Assert.True(validation.IsFailure);
        Assert.True(validation.TryGetErrors(out var errors));
        Assert.Single(errors);
        Assert.Equal("error", errors[0]);
    }

    [Fact]
    public void Invalid_WithMultipleErrors_CreatesFailedValidation()
    {
        // Arrange & Act
        var validation = Validation<int, string>.Invalid(["error1", "error2", "error3"]);

        // Assert
        Assert.True(validation.IsFailure);
        Assert.True(validation.TryGetErrors(out var errors));
        Assert.Equal(3, errors.Count);
        Assert.Equal(new[] { "error1", "error2", "error3" }, errors);
    }


    [Fact]
    public void TryGetValue_WithSuccess_ReturnsTrue()
    {
        // Arrange
        var validation = Validation<int, string>.Valid(42);

        // Act
        var success = validation.TryGetValue(out var value);

        // Assert
        Assert.True(success);
        Assert.Equal(42, value);
    }

    [Fact]
    public void TryGetValue_WithFailure_ReturnsFalse()
    {
        // Arrange
        var validation = Validation<int, string>.Invalid("error");

        // Act
        var success = validation.TryGetValue(out var value);

        // Assert
        Assert.False(success);
        Assert.Equal(0, value);
    }

    [Fact]
    public void TryGetErrors_WithFailure_ReturnsTrue()
    {
        // Arrange
        var validation = Validation<int, string>.Invalid(["error1", "error2"]);

        // Act
        var success = validation.TryGetErrors(out var errors);

        // Assert
        Assert.True(success);
        Assert.Equal(2, errors.Count);
    }

    [Fact]
    public void TryGetErrors_WithSuccess_ReturnsFalse()
    {
        // Arrange
        var validation = Validation<int, string>.Valid(42);

        // Act
        var success = validation.TryGetErrors(out var errors);

        // Assert
        Assert.False(success);
        Assert.Empty(errors);
    }


    [Fact]
    public void Match_WithSuccess_ExecutesSuccessFunction()
    {
        // Arrange
        var validation = Validation<int, string>.Valid(42);

        // Act
        var result = validation.Match(
            v => $"Value: {v}",
            errors => $"Errors: {string.Join(", ", errors)}");

        // Assert
        Assert.Equal("Value: 42", result);
    }

    [Fact]
    public void Match_WithFailure_ExecutesFailureFunction()
    {
        // Arrange
        var validation = Validation<int, string>.Invalid(["error1", "error2"]);

        // Act
        var result = validation.Match(
            v => $"Value: {v}",
            errors => $"Errors: {string.Join(", ", errors)}");

        // Assert
        Assert.Equal("Errors: error1, error2", result);
    }


    [Fact]
    public void Match_Actions_ExecutesOnlySuccessWithValue()
    {
        var validation = Validation<int, string>.Valid(42);
        var value = 0;
        var failureCalls = 0;

        validation.Match(v => { value = v; }, _ => { failureCalls++; });

        Assert.Equal(42, value);
        Assert.Equal(0, failureCalls);
    }

    [Fact]
    public void Match_Actions_ExecutesOnlyFailureWithAllErrors()
    {
        var validation = Validation<int, string>.Invalid(["first", "second"]);
        var successCalls = 0;
        ImmutableList<string>? received = null;

        validation.Match(_ => { successCalls++; }, errors => { received = errors; });

        Assert.Equal(0, successCalls);
        Assert.NotNull(received);
        Assert.Equal(new[] { "first", "second" }, received);
        Assert.Same(Assert.IsType<Validation<int, string>.Failure>(validation).Errors, received);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Match_Actions_RejectsNullHandlersBeforeDispatch(bool isSuccess)
    {
        var validation = isSuccess ? Validation<int, string>.Valid(1) : Validation<int, string>.Invalid("error");
        var calls = 0;
        Action<int> onSuccess = _ => calls++;
        Action<ImmutableList<string>> onFailure = _ => calls++;

        Assert.Equal("onSuccess", Assert.Throws<ArgumentNullException>(() => validation.Match(null!, onFailure)).ParamName);
        Assert.Equal("onFailure", Assert.Throws<ArgumentNullException>(() => validation.Match(onSuccess, null!)).ParamName);
        Assert.Equal(0, calls);
    }

    [Fact]
    public void Map_WithSuccess_TransformsValue()
    {
        // Arrange
        var validation = Validation<int, string>.Valid(42);

        // Act
        var result = validation.Map(x => x * 2);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var value));
        Assert.Equal(84, value);
    }

    [Fact]
    public void Map_WithFailure_ReturnsErrorsUnchanged()
    {
        // Arrange
        var validation = Validation<int, string>.Invalid(["error1", "error2"]);

        // Act
        var result = validation.Map(x => x * 2);

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetErrors(out var errors));
        Assert.Equal(2, errors.Count);
    }

    [Fact]
    public void MapErrors_WithFailure_TransformsErrors()
    {
        // Arrange
        var validation = Validation<int, string>.Invalid(["error1", "error2"]);

        // Act
        var result = validation.MapErrors(e => e.ToUpper());

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetErrors(out var errors));
        Assert.Equal(new[] { "ERROR1", "ERROR2" }, errors);
    }

    [Fact]
    public void MapErrors_WithSuccess_ReturnsValueUnchanged()
    {
        // Arrange
        var validation = Validation<int, string>.Valid(42);

        // Act
        var result = validation.MapErrors(e => e.ToUpper());

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var value));
        Assert.Equal(42, value);
    }


    [Fact]
    public void ToResult_WithErrorCombiner_Success()
    {
        // Arrange
        var validation = Validation<int, string>.Valid(42);

        // Act
        var result = validation.ToResult(errors => string.Join("; ", errors));

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var value));
        Assert.Equal(42, value);
    }

    [Fact]
    public void ToResult_WithErrorCombiner_CombinesErrors()
    {
        // Arrange
        var validation = Validation<int, string>.Invalid(["error1", "error2", "error3"]);

        // Act
        var result = validation.ToResult(errors => string.Join("; ", errors));

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetError(out var error));
        Assert.Equal("error1; error2; error3", error);
    }

    [Fact]
    public void ToResultFirstError_WithSuccess_ReturnsOk()
    {
        // Arrange
        var validation = Validation<int, string>.Valid(42);

        // Act
        var result = validation.ToResultFirstError();

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var value));
        Assert.Equal(42, value);
    }

    [Fact]
    public void ToResultFirstError_WithFailure_ReturnsFirstError()
    {
        // Arrange
        var validation = Validation<int, string>.Invalid(["error1", "error2", "error3"]);

        // Act
        var result = validation.ToResultFirstError();

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetError(out var error));
        Assert.Equal("error1", error);
    }


    [Fact]
    public void Apply_TwoValidations_BothSuccess_CombinesValues()
    {
        // Arrange
        var v1 = Validation<string, string>.Valid("John");
        var v2 = Validation<int, string>.Valid(30);

        // Act
        var result = ValidationExtensions.Apply(
            v1, v2,
            (name, age) => $"{name} is {age} years old");

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var value));
        Assert.Equal("John is 30 years old", value);
    }

    [Fact]
    public void Apply_TwoValidations_FirstFails_ReturnsFirstError()
    {
        // Arrange
        var v1 = Validation<string, string>.Invalid("Name error");
        var v2 = Validation<int, string>.Valid(30);

        // Act
        var result = ValidationExtensions.Apply(
            v1, v2,
            (name, age) => $"{name} is {age} years old");

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetErrors(out var errors));
        Assert.Single(errors);
        Assert.Equal("Name error", errors[0]);
    }

    [Fact]
    public void Apply_TwoValidations_SecondFails_ReturnsSecondError()
    {
        // Arrange
        var v1 = Validation<string, string>.Valid("John");
        var v2 = Validation<int, string>.Invalid("Age error");

        // Act
        var result = ValidationExtensions.Apply(
            v1, v2,
            (name, age) => $"{name} is {age} years old");

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetErrors(out var errors));
        Assert.Single(errors);
        Assert.Equal("Age error", errors[0]);
    }

    [Fact]
    public void Apply_TwoValidations_BothFail_AccumulatesErrors()
    {
        // Arrange
        var v1 = Validation<string, string>.Invalid("Name error");
        var v2 = Validation<int, string>.Invalid("Age error");

        // Act
        var result = ValidationExtensions.Apply(
            v1, v2,
            (name, age) => $"{name} is {age} years old");

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetErrors(out var errors));
        Assert.Equal(2, errors.Count);
        Assert.Contains("Name error", errors);
        Assert.Contains("Age error", errors);
    }

    [Fact]
    public void Apply_ThreeValidations_AllSuccess_CombinesValues()
    {
        // Arrange
        var v1 = Validation<string, string>.Valid("John");
        var v2 = Validation<string, string>.Valid("john@example.com");
        var v3 = Validation<int, string>.Valid(30);

        // Act
        var result = ValidationExtensions.Apply(
            v1, v2, v3,
            (name, email, age) => new TestUser(name, email, age));

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var user));
        Assert.Equal("John", user!.Name);
        Assert.Equal("john@example.com", user.Email);
        Assert.Equal(30, user.Age);
    }

    [Fact]
    public void Apply_ThreeValidations_AllFail_AccumulatesAllErrors()
    {
        // Arrange
        var v1 = Validation<string, string>.Invalid("Name error");
        var v2 = Validation<string, string>.Invalid("Email error");
        var v3 = Validation<int, string>.Invalid("Age error");

        // Act
        var result = ValidationExtensions.Apply(
            v1, v2, v3,
            (name, email, age) => new TestUser(name, email, age));

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetErrors(out var errors));
        Assert.Equal(3, errors.Count);
        Assert.Contains("Name error", errors);
        Assert.Contains("Email error", errors);
        Assert.Contains("Age error", errors);
    }

    [Fact]
    public void Apply_FourValidations_AllSuccess_CombinesValues()
    {
        // Arrange
        var v1 = Validation<string, string>.Valid("John");
        var v2 = Validation<string, string>.Valid("john@example.com");
        var v3 = Validation<int, string>.Valid(30);
        var v4 = Validation<string, string>.Valid("USA");

        // Act
        var result = ValidationExtensions.Apply(
            v1, v2, v3, v4,
            (name, email, age, country) => $"{name}, {email}, {age}, {country}");

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var value));
        Assert.Equal("John, john@example.com, 30, USA", value);
    }

    [Fact]
    public void Apply_FourValidations_MixedResults_AccumulatesAllErrors()
    {
        // Arrange
        var v1 = Validation<string, string>.Valid("John");
        var v2 = Validation<string, string>.Invalid("Email error");
        var v3 = Validation<int, string>.Valid(30);
        var v4 = Validation<string, string>.Invalid("Country error");

        // Act
        var result = ValidationExtensions.Apply(
            v1, v2, v3, v4,
            (name, email, age, country) => $"{name}, {email}, {age}, {country}");

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetErrors(out var errors));
        Assert.Equal(2, errors.Count);
        Assert.Contains("Email error", errors);
        Assert.Contains("Country error", errors);
    }


    [Fact]
    public void Bind_WithSuccess_ChainsValidation()
    {
        // Arrange
        var validation = Validation<int, string>.Valid(42);

        // Act
        var result = validation.Bind(x =>
            x > 0
                ? Validation<string, string>.Valid($"Positive: {x}")
                : Validation<string, string>.Invalid("Not positive"));

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var value));
        Assert.Equal("Positive: 42", value);
    }

    [Fact]
    public void Bind_WithFailure_ReturnsErrorsUnchanged()
    {
        // Arrange
        var validation = Validation<int, string>.Invalid(["error1", "error2"]);

        // Act
        var result = validation.Bind(x =>
            Validation<string, string>.Valid($"Value: {x}"));

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetErrors(out var errors));
        Assert.Equal(2, errors.Count);
    }

    [Fact]
    public void Bind_SuccessThenFailure_ReturnsNewError()
    {
        // Arrange
        var validation = Validation<int, string>.Valid(42);

        // Act
        var result = validation.Bind(_ =>
            Validation<string, string>.Invalid("Validation failed"));

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetErrors(out var errors));
        Assert.Single(errors);
        Assert.Equal("Validation failed", errors[0]);
    }


    [Fact]
    public void Sequence_AllSuccess_ReturnsAllValues()
    {
        // Arrange
        var validations = new[]
        {
            Validation<int, string>.Valid(1),
            Validation<int, string>.Valid(2),
            Validation<int, string>.Valid(3)
        };

        // Act
        var result = validations.Sequence();

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(result.TryGetValue(out var values));
        Assert.Equal([1, 2, 3], values);
    }

    [Fact]
    public void Sequence_SomeFail_AccumulatesAllErrors()
    {
        // Arrange
        var validations = new[]
        {
            Validation<int, string>.Valid(1),
            Validation<int, string>.Invalid("error1"),
            Validation<int, string>.Valid(3),
            Validation<int, string>.Invalid("error2")
        };

        // Act
        var result = validations.Sequence();

        // Assert
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetErrors(out var errors));
        Assert.Equal(2, errors.Count);
        Assert.Contains("error1", errors);
        Assert.Contains("error2", errors);
    }


    [Fact]
    public void OnSuccess_WithSuccess_ExecutesAction()
    {
        // Arrange
        var validation = Validation<int, string>.Valid(42);
        var executed = false;
        var capturedValue = 0;

        // Act
        var result = validation.OnSuccess(value =>
        {
            executed = true;
            capturedValue = value;
        });

        // Assert
        Assert.True(executed);
        Assert.Equal(42, capturedValue);
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void OnFailure_WithFailure_ExecutesAction()
    {
        // Arrange
        var validation = Validation<int, string>.Invalid(["error1", "error2"]);
        var executed = false;
        var capturedErrors = ImmutableList<string>.Empty;

        // Act
        var result = validation.OnFailure(errors =>
        {
            executed = true;
            capturedErrors = errors;
        });

        // Assert
        Assert.True(executed);
        Assert.Equal(2, capturedErrors.Count);
        Assert.True(result.IsFailure);
    }


    [Fact]
    public void Integration_FormValidation_AllFieldsValid()
    {
        // Arrange
        var form = new RegistrationForm("John Doe", "john@example.com", 30, "password123");

        // Act
        var validation = ValidateForm(form);

        // Assert
        Assert.True(validation.IsSuccess);
        Assert.True(validation.TryGetValue(out var user));
        Assert.Equal("John Doe", user!.Name);
    }

    [Fact]
    public void Integration_FormValidation_AllFieldsInvalid_AccumulatesAllErrors()
    {
        // Arrange
        var form = new RegistrationForm("", "invalid-email", 15, "short");

        // Act
        var validation = ValidateForm(form);

        // Assert
        Assert.True(validation.IsFailure);
        Assert.True(validation.TryGetErrors(out var errors));
        Assert.Equal(4, errors.Count);
        Assert.Contains(errors, e => e.Contains("Name"));
        Assert.Contains(errors, e => e.Contains("Email"));
        Assert.Contains(errors, e => e.Contains("Age"));
        Assert.Contains(errors, e => e.Contains("Password"));
    }

    [Fact]
    public void Integration_FormValidation_SomeFieldsInvalid_ShowsSpecificErrors()
    {
        // Arrange
        var form = new RegistrationForm("John Doe", "invalid-email", 30, "password123");

        // Act
        var validation = ValidateForm(form);

        // Assert
        Assert.True(validation.IsFailure);
        Assert.True(validation.TryGetErrors(out var errors));
        Assert.Single(errors);
        Assert.Contains("Email", errors[0]);
    }

    private static Validation<TestUser, string> ValidateForm(RegistrationForm form)
    {
        return ValidationExtensions.Apply(
            ValidateName(form.Name),
            ValidateEmail(form.Email),
            ValidateAge(form.Age),
            ValidatePassword(form.Password),
            (name, email, age, _) => new TestUser(name, email, age));
    }

    private static Validation<string, string> ValidateName(string name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length >= 3
            ? Validation<string, string>.Valid(name)
            : Validation<string, string>.Invalid("Name must be at least 3 characters");

    private static Validation<string, string> ValidateEmail(string email) =>
        email.Contains('@') && email.Contains('.')
            ? Validation<string, string>.Valid(email)
            : Validation<string, string>.Invalid("Email must be valid");

    private static Validation<int, string> ValidateAge(int age) =>
        age is >= 18 and <= 120
            ? Validation<int, string>.Valid(age)
            : Validation<int, string>.Invalid("Age must be between 18 and 120");

    private static Validation<string, string> ValidatePassword(string password) =>
        password.Length >= 8
            ? Validation<string, string>.Valid(password)
            : Validation<string, string>.Invalid("Password must be at least 8 characters");


    [Fact]
    public void Integration_ConfigValidation_AllValid()
    {
        // Arrange
        var config = new AppConfig("localhost:5432", "localhost:6379", true, 30);

        // Act
        var validation = ValidateConfig(config);

        // Assert
        Assert.True(validation.IsSuccess);
    }

    [Fact]
    public void Integration_ConfigValidation_MultipleErrors()
    {
        // Arrange
        var config = new AppConfig("", "", false, -1);

        // Act
        var validation = ValidateConfig(config);

        // Assert
        Assert.True(validation.IsFailure);
        Assert.True(validation.TryGetErrors(out var errors));
        Assert.True(errors.Count >= 2); // At least database and timeout errors
    }

    private static Validation<AppConfig, string> ValidateConfig(AppConfig config)
    {
        return ValidationExtensions.Apply(
            ValidateDatabase(config.DatabaseUrl),
            ValidateCache(config.CacheUrl),
            ValidateLogging(config.EnableLogging),
            ValidateTimeout(config.TimeoutSeconds),
            (_, _, _, _) => config);
    }

    private static Validation<string, string> ValidateDatabase(string url) =>
        !string.IsNullOrWhiteSpace(url)
            ? Validation<string, string>.Valid(url)
            : Validation<string, string>.Invalid("Database URL is required");

    private static Validation<string, string> ValidateCache(string url) =>
        !string.IsNullOrWhiteSpace(url)
            ? Validation<string, string>.Valid(url)
            : Validation<string, string>.Invalid("Cache URL is required");

    private static Validation<bool, string> ValidateLogging(bool enabled) =>
        Validation<bool, string>.Valid(enabled); // Always valid

    private static Validation<int, string> ValidateTimeout(int seconds) =>
        seconds is > 0 and <= 300
            ? Validation<int, string>.Valid(seconds)
            : Validation<int, string>.Invalid("Timeout must be between 1 and 300 seconds");


    [Fact]
    public void Comparison_Result_StopsAtFirstError()
    {
        // Arrange
        var form = new RegistrationForm("", "invalid-email", 15, "short");

        // Act - Using Result (stops at first error)
        var result = ValidateNameResult(form.Name)
            .Bind(_ => ValidateEmailResult(form.Email))
            .Bind(_ => ValidateAgeResult(form.Age))
            .Bind(_ => ValidatePasswordResult(form.Password));

        // Assert - Only sees first error
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetError(out var error));
        Assert.Contains("Name", error);
    }

    private static Result<string, string> ValidateNameResult(string name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length >= 3
            ? Result<string, string>.Ok(name)
            : Result<string, string>.Err("Name must be at least 3 characters");

    private static Result<string, string> ValidateEmailResult(string email) =>
        email.Contains('@')
            ? Result<string, string>.Ok(email)
            : Result<string, string>.Err("Email must be valid");

    private static Result<int, string> ValidateAgeResult(int age) =>
        age >= 18
            ? Result<int, string>.Ok(age)
            : Result<int, string>.Err("Age must be at least 18");

    private static Result<string, string> ValidatePasswordResult(string password) =>
        password.Length >= 8
            ? Result<string, string>.Ok(password)
            : Result<string, string>.Err("Password must be at least 8 characters");


    [Fact]
    public void ToString_Valid_UsesDocumentedFormat()
    {
        var validation = Validation<int, string>.Valid(42);

        Assert.Equal("Valid(42)", validation.ToString());
    }

    [Fact]
    public void ToString_InvalidWithSingleError_UsesDocumentedFormat()
    {
        var validation = Validation<int, string>.Invalid("Must be positive");

        Assert.Equal("Invalid([Must be positive])", validation.ToString());
    }

    [Fact]
    public void ToString_InvalidWithMultipleErrors_ListsAllErrors()
    {
        var validation = Validation<int, string>.Invalid(["Email is required", "Age must be at least 18"]);

        Assert.Equal("Invalid([Email is required, Age must be at least 18])", validation.ToString());
    }

    [Fact]
    public void ToString_Interpolated_DoesNotExposeRecordInternals()
    {
        var validation = Validation<int, string>.Invalid("bad");

        var text = $"{validation}";

        Assert.DoesNotContain("ImmutableList", text);
        Assert.DoesNotContain("IsSuccess", text);
    }

    private record TestUser(string Name, string Email, int Age);

    private record RegistrationForm(string Name, string Email, int Age, string Password);

    private record AppConfig(string DatabaseUrl, string CacheUrl, bool EnableLogging, int TimeoutSeconds);
}