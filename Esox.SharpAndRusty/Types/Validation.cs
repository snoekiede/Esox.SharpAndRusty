using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

// ReSharper disable HeapView.ObjectAllocation.Evident
// ReSharper disable HeapView.ObjectAllocation
namespace Esox.SharpAndRusty.Types;

/// <summary>
///     Represents a validation result that can either succeed with a value or fail with a collection of errors.
///     Unlike <see cref="Result{T, E}" />, Validation accumulates ALL errors instead of stopping at the first one.
/// </summary>
/// <typeparam name="T">The type of the success value.</typeparam>
/// <typeparam name="E">The type of the error values.</typeparam>
/// <remarks>
///     Validation is perfect for scenarios where you want to collect all validation errors at once:
///     - Form validation (show all field errors)
///     - Configuration validation (report all missing/invalid settings)
///     - Multi-field business rule validation
/// </remarks>
public abstract record Validation<T, E>
{
    private Validation()
    {
    }

    /// <summary>
    ///     Gets a value indicating whether the validation succeeded.
    /// </summary>
    public bool IsSuccess => this is Success;

    /// <summary>
    ///     Gets a value indicating whether the validation failed.
    /// </summary>
    public bool IsFailure => this is Failure;

    /// <summary>
    ///     Attempts to get the success value.
    /// </summary>
    /// <param name="value">When this method returns, contains the success value if present; otherwise, the default value.</param>
    /// <returns><c>true</c> if the validation succeeded; otherwise, <c>false</c>.</returns>
    public bool TryGetValue([MaybeNullWhen(false)] out T value)
    {
        if (this is Success success)
        {
            value = success.Value;
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>
    ///     Attempts to get the error collection.
    /// </summary>
    /// <param name="errors">When this method returns, contains the errors if present; otherwise, an empty list.</param>
    /// <returns><c>true</c> if the validation failed; otherwise, <c>false</c>.</returns>
    public bool TryGetErrors(out ImmutableList<E> errors)
    {
        if (this is Failure failure)
        {
            errors = failure.Errors;
            return true;
        }

        errors = [];
        return false;
    }

    /// <summary>
    ///     Executes one of two functions depending on whether the validation succeeded or failed.
    /// </summary>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="onSuccess">The function to execute if the validation succeeded.</param>
    /// <param name="onFailure">The function to execute if the validation failed, receiving all errors.</param>
    /// <returns>The result of the executed function.</returns>
    public TResult Match<TResult>(
        Func<T, TResult> onSuccess,
        Func<ImmutableList<E>, TResult> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        return this switch
        {
            Success success => onSuccess(success.Value),
            Failure failure => onFailure(failure.Errors),
            _ => throw new InvalidOperationException("Validation is in an invalid state.")
        };
    }

    /// <summary>
    ///     Executes one of two actions depending on whether the validation succeeded or failed.
    /// </summary>
    /// <param name="onSuccess">The action to execute if the validation succeeded.</param>
    /// <param name="onFailure">The action to execute if the validation failed, receiving all errors.</param>
    /// <exception cref="ArgumentNullException">Thrown when either action is null.</exception>
    public void Match(Action<T> onSuccess, Action<ImmutableList<E>> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);

        switch (this)
        {
            case Success success:
                onSuccess(success.Value);
                break;
            case Failure failure:
                onFailure(failure.Errors);
                break;
            default:
                throw new InvalidOperationException("Validation is in an invalid state.");
        }
    }

    /// <summary>
    ///     Transforms the success value if present, otherwise returns the errors unchanged.
    /// </summary>
    /// <typeparam name="TResult">The type of the transformed value.</typeparam>
    /// <param name="mapper">A function that transforms the success value.</param>
    /// <returns>A new validation with the transformed value or the original errors.</returns>
    public Validation<TResult, E> Map<TResult>(Func<T, TResult> mapper)
    {
        ArgumentNullException.ThrowIfNull(mapper, nameof(mapper));

        return this switch
        {
            Success success => new Validation<TResult, E>.Success(mapper(success.Value)),
            Failure failure => new Validation<TResult, E>.Failure(failure.Errors),
            _ => throw new InvalidOperationException("Validation is in an invalid state.")
        };
    }

    /// <summary>
    ///     Transforms the error collection if present, otherwise returns the success value unchanged.
    /// </summary>
    /// <typeparam name="E2">The type of the transformed errors.</typeparam>
    /// <param name="errorMapper">A function that transforms each error.</param>
    /// <returns>A new validation with the transformed errors or the original success value.</returns>
    public Validation<T, E2> MapErrors<E2>(Func<E, E2> errorMapper)
    {
        ArgumentNullException.ThrowIfNull(errorMapper);

        return this switch
        {
            Success success => new Validation<T, E2>.Success(success.Value),
            Failure failure => new Validation<T, E2>.Failure(
                [.. failure.Errors.Select(errorMapper)]),
            _ => throw new InvalidOperationException("Validation is in an invalid state.")
        };
    }

    /// <summary>
    ///     Converts the validation to a Result, combining all errors if present.
    /// </summary>
    /// <param name="errorCombiner">A function that combines multiple errors into a single error.</param>
    /// <returns>A Result containing the value or the combined error.</returns>
    public Result<T, E> ToResult(Func<ImmutableList<E>, E> errorCombiner)
    {
        ArgumentNullException.ThrowIfNull(errorCombiner, nameof(errorCombiner));

        return this switch
        {
            Success success => Result<T, E>.Ok(success.Value),
            Failure failure => Result<T, E>.Err(errorCombiner(failure.Errors)),
            _ => throw new InvalidOperationException("Validation is in an invalid state.")
        };
    }

    /// <summary>
    ///     Converts the validation to a Result using the first error.
    /// </summary>
    /// <returns>A Result containing the value or the first error.</returns>
    public Result<T, E> ToResultFirstError()
    {
        return this switch
        {
            Success success => Result<T, E>.Ok(success.Value),
            Failure failure => Result<T, E>.Err(failure.Errors.First()),
            _ => throw new InvalidOperationException("Validation is in an invalid state.")
        };
    }

    /// <summary>
    ///     Creates a successful validation.
    /// </summary>
    public static Validation<T, E> Valid(T value) => new Success(value);

    /// <summary>
    ///     Creates a failed validation with a single error.
    /// </summary>
    public static Validation<T, E> Invalid(E error) => new Failure(error);

    /// <summary>
    ///     Creates a failed validation with multiple errors.
    /// </summary>
    public static Validation<T, E> Invalid(IEnumerable<E> errors) => new Failure(errors);

    /// <summary>
    /// Returns a string representation of this validation and its errors or value.
    /// </summary>
    /// <returns>A string describing the validation state.</returns>
    public sealed override string ToString()
    {
        return this switch
        {
            Success success => $"Valid({success.Value})",
            Failure failure => $"Invalid([{string.Join(", ", failure.Errors)}])",
            _ => "Validation(invalid)"
        };
    }

    /// <summary>
    ///     Represents a successful validation with a value.
    /// </summary>
    public sealed record Success(T Value) : Validation<T, E>;

    /// <summary>
    ///     Represents a failed validation with one or more errors.
    /// </summary>
    public sealed record Failure(ImmutableList<E> Errors) : Validation<T, E>
    {
        /// <summary>
        ///     Gets the errors. Always contains at least one error.
        /// </summary>
        /// <exception cref="ArgumentNullException">Thrown when the value is null.</exception>
        /// <exception cref="ArgumentException">Thrown when the value is empty.</exception>
        public ImmutableList<E> Errors
        {
            get;
            init => field = RequireErrors(value);
        } = RequireErrors(Errors);

        private static ImmutableList<E> RequireErrors(ImmutableList<E> errors)
        {
            ArgumentNullException.ThrowIfNull(errors);
            if (errors.IsEmpty)
            {
                throw new ArgumentException("A failed validation requires at least one error.", nameof(errors));
            }

            return errors;
        }

        /// <summary>
        ///     Creates a Failure with a single error.
        /// </summary>
        public Failure(E error) : this([error])
        {
        }

        /// <summary>
        ///     Creates a Failure with multiple errors.
        /// </summary>
        public Failure(IEnumerable<E> errors) : this([.. errors])
        {
        }
    }
}