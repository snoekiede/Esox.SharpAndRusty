# Esox.SharpAndRusty.Analyzers

A Roslyn analyzer that enforces proper handling of `Result<T, E>` and `Option<T>` types from the Esox.SharpAndRusty
library, similar to Rust's `#[must_use]` attribute.

## Features

### ESOX1001: Result value must be used

This analyzer warns when a method returning `Result<T, E>` is called but its return value is ignored. This prevents
developers from accidentally ignoring potential errors.

**❌ Bad:**

```csharp
public Result<int, string> GetValue() => Result<int, string>.Ok(42);

public void Process()
{
    GetValue(); // Warning ESOX1001
}

public void ProcessExpression() => GetValue(); // Warning ESOX1001
Action process = () => GetValue(); // Warning ESOX1001
```

**✅ Good:**

```csharp
public void Process()
{
    var result = GetValue();
    
    // Or use it directly
    result.Match(
        ok => Console.WriteLine($"Success: {ok}"),
        err => Console.WriteLine($"Error: {err}"));
        
    // Or explicitly discard if you really don't care (not recommended)
    _ = GetValue();
}
```

### ESOX1002: Option value must be used

This analyzer warns when a method returning `Option<T>` is called but its return value is ignored.

**❌ Bad:**

```csharp
public Option<string> GetName() => new Option<string>.Some("John");

public void Process()
{
    GetName(); // Warning ESOX1002
}
```

**✅ Good:**

```csharp
public void Process()
{
    var nameOption = GetName();
    
    // Handle it properly
    if (nameOption is Option<string>.Some(var name))
    {
        Console.WriteLine($"Name: {name}");
    }
}
```

### ESOX1003: Result must not be default-initialized

`Result<T, E>` is a struct, so `default(Result<T, E>)` is always possible. In core 2.0 and later, accessing the state of an uninitialized result throws `InvalidOperationException`. Earlier core versions report failure with a default error instead. This analyzer warns on `default(Result<T, E>)`, the `default` literal converted to `Result<T, E>`, and `new Result<T, E>()`; it cannot detect every default value, such as uninitialized array elements.

**❌ Bad:**

```csharp
Result<int, string> a = default;                 // Warning ESOX1003
var b = new Result<int, string>();               // Warning ESOX1003
```

**✅ Good:**

```csharp
var ok = Result<int, string>.Ok(42);
var err = Result<int, string>.Err("failed");
```

### ESOX1004: Avoid throwing result extraction (optional)

Disabled by default, this rule warns on the library's `Unwrap()` and `Expect()` methods for `Result<T, E>` and `ExtendedResult<T, TE>`, including explicit static calls. These methods throw on failure; consider handling both cases with `Match` instead. Enable the rule in `.editorconfig` as shown below. It does not flag custom methods with the same names or other potentially throwing APIs.

### Awaited results

ESOX1001 and ESOX1002 also apply when an awaited expression produces a result or option and its value is ignored. This includes tasks, value tasks, variables, properties, custom awaitables and `.ConfigureAwait(...)`. Expression-bodied void methods and local functions, `Action` lambdas, and async expression bodies that discard an awaited value are also checked. Assigned, returned, handled and explicitly discarded values are treated as used.

### IDE code fixes

For ESOX1001 and ESOX1002 on expression statements, the IDE can explicitly discard the value or scaffold a `Match` call. The scaffold throws `NotImplementedException` in each branch: replace both placeholders with appropriate handling. The discard fix is not offered when `_` refers to an existing symbol. Both fixes retain an `await` and evaluate the original expression once. Fixes are not currently offered for expression-bodied methods or lambdas; convert them to a block to handle or explicitly discard the result.

## Installation

The analyzer is available as a separate optional package:

```bash
# First, install the core library (required)
dotnet add package Esox.SharpAndRusty

# Then, optionally install the analyzer for compile-time warnings
dotnet add package Esox.SharpAndRusty.Analyzers
```

Once installed, the analyzer warns about directly ignored Result and Option return values in your IDE and during builds. It does not prove that values are handled: assigning a result to a variable, passing it to another method, or accessing a member counts as use. Generated code is not analyzed.

## Rationale

In Rust, the `Result` type is annotated with `#[must_use]`, which causes the compiler to emit a warning if a Result is
not used. This is a powerful safety feature that prevents developers from accidentally ignoring errors.

This analyzer brings the same safety to C# code using the Esox.SharpAndRusty library, helping create more robust
applications.

## Configuration

ESOX1001 through ESOX1003 are enabled by default with **Warning** severity; ESOX1004 is opt-in. Configure them in your `.editorconfig` or `globalconfig` file:

```ini
# Enable optional strict result extraction checks
dotnet_diagnostic.ESOX1004.severity = warning

# Promote to error
dotnet_diagnostic.ESOX1001.severity = error
dotnet_diagnostic.ESOX1002.severity = error
dotnet_diagnostic.ESOX1003.severity = error

# Or disable (not recommended)
dotnet_diagnostic.ESOX1001.severity = none
dotnet_diagnostic.ESOX1002.severity = none
dotnet_diagnostic.ESOX1003.severity = none
```

## Suppression

If you have a legitimate reason to not handle a Result or Option (rare!), you can:

1. **Explicitly discard it:**
   ```csharp
   _ = GetValue(); // Shows intent
   ```

2. **Suppress the warning:**
   ```csharp
   #pragma warning disable ESOX1001
   GetValue();
   #pragma warning restore ESOX1001
   ```

## How It Works

The analyzer detects when:

- A method call returns `Result<T, E>` or `Option<T>`
- The return value is not:
    - Assigned to a variable
    - Returned from the calling method
    - Used as an argument
    - Used in pattern matching
    - Used in any other meaningful way

## Contributing

Contributions are welcome! Please see the [main repository](https://github.com/snoekiede/Esox.SharpAndRusty) for
contribution guidelines.

## License

This analyzer is part of the Esox.SharpAndRusty project and is licensed under the same terms.

## ⚠️ Disclaimer

This analyzer is provided "as is" without warranty of any kind, either express or implied, including but not limited to the warranties of merchantability, fitness for a particular purpose, and non-infringement. In no event shall the authors or copyright holders be liable for any claim, damages, or other liability, whether in an action of contract, tort, or otherwise, arising from, out of, or in connection with the software or the use or other dealings in the software.

**Use at your own risk.** It is your responsibility to evaluate its suitability for your specific use case and test it in your environment before deployment.

