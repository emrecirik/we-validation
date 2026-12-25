namespace We.Validation;

/// <summary>The outcome of a validation.</summary>
public sealed class ValidationResult
{
    /// <summary>Creates a result with the given failures.</summary>
    /// <param name="errors">The failures; none means valid.</param>
    public ValidationResult(IEnumerable<ValidationFailure>? errors = null) => Errors = errors?.ToArray() ?? [];

    /// <summary><see langword="true"/> when there are no failures.</summary>
    public bool IsValid => Errors.Count == 0;

    /// <summary>The failures, in rule order.</summary>
    public IReadOnlyList<ValidationFailure> Errors { get; }

    /// <summary>Groups the error messages by property path, e.g. for an ASP.NET Core <c>ValidationProblemDetails</c>.</summary>
    /// <returns>Property path to its messages.</returns>
    public IDictionary<string, string[]> ToDictionary() =>
        Errors.GroupBy(e => e.PropertyName).ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
}

/// <summary>A single validation failure.</summary>
/// <param name="PropertyName">The property path, e.g. <c>Customer.Code</c> or <c>Lines[2].Quantity</c>.</param>
/// <param name="ErrorMessage">The formatted error message.</param>
/// <param name="ErrorCode">The error code; the rule name (e.g. <c>NotEmpty</c>) unless overridden.</param>
/// <param name="AttemptedValue">The invalid value; <see langword="null"/> when the rule uses <c>OmitAttemptedValue()</c>.</param>
public sealed record ValidationFailure(string PropertyName, string ErrorMessage, string ErrorCode, object? AttemptedValue)
{
    /// <summary>How serious the failure is; <see cref="Severity.Error"/> unless the rule uses <c>WithSeverity</c>.</summary>
    public Severity Severity { get; init; } = Severity.Error;
}

/// <summary>Thrown by <see cref="ValidatorExtensions.ValidateAndThrowAsync{T}"/> when validation fails.</summary>
public sealed class ValidationException : Exception
{
    /// <summary>Creates the exception from the failures.</summary>
    /// <param name="errors">The failures.</param>
    public ValidationException(IEnumerable<ValidationFailure> errors)
        : this(errors as IReadOnlyList<ValidationFailure> ?? errors.ToArray())
    {
    }

    private ValidationException(IReadOnlyList<ValidationFailure> errors)
        : base("Validation failed:" + string.Concat(errors.Select(e => $"{Environment.NewLine} -- {e.PropertyName}: {e.ErrorMessage}")))
        => Errors = errors;

    /// <summary>The failures.</summary>
    public IReadOnlyList<ValidationFailure> Errors { get; }
}

/// <summary>Chooses which rule sets a validation runs; see <see cref="ValidatorExtensions.Validate{T}(IValidator{T}, T, Action{ValidationStrategy})"/>.</summary>
public sealed class ValidationStrategy
{
    /// <summary>The name that stands for the rules declared outside any <c>RuleSet</c>.</summary>
    public const string DefaultRuleSet = "default";

    private readonly List<string> _ruleSets = [];
    private bool _includeDefault;
    private bool _all;

    internal ValidationStrategy()
    {
    }

    /// <summary>Runs the rules of the named rule sets (case-insensitive). <c>"default"</c> adds the rules outside any rule set.</summary>
    /// <param name="ruleSets">The rule set names.</param>
    /// <returns>This strategy.</returns>
    public ValidationStrategy IncludeRuleSets(params string[] ruleSets)
    {
        ArgumentNullException.ThrowIfNull(ruleSets);
        _ruleSets.AddRange(ruleSets);
        return this;
    }

    /// <summary>Also runs the rules declared outside any rule set.</summary>
    /// <returns>This strategy.</returns>
    public ValidationStrategy IncludeRulesNotInRuleSet()
    {
        _includeDefault = true;
        return this;
    }

    /// <summary>Runs every rule, in or out of a rule set.</summary>
    /// <returns>This strategy.</returns>
    public ValidationStrategy IncludeAllRuleSets()
    {
        _all = true;
        return this;
    }

    internal Internal.RuleSetSelector ToSelector() => new(_ruleSets, _includeDefault, _all);
}

/// <summary>State of one validation run, passed to <see cref="IPropertyValidator{T, TProperty}"/>.</summary>
/// <typeparam name="T">The validated type.</typeparam>
public sealed class ValidationContext<T>
{
    internal readonly Dictionary<string, object?> Arguments = new(StringComparer.Ordinal);
    internal readonly List<ValidationFailure> Failures = [];

    internal ValidationContext(T instance, Internal.RuleSetSelector selector)
    {
        InstanceToValidate = instance;
        Selector = selector;
    }

    internal Internal.RuleSetSelector Selector { get; }

    /// <summary>The object being validated.</summary>
    public T InstanceToValidate { get; }

    /// <summary>The path of the property being checked, e.g. <c>Lines[2].Quantity</c>.</summary>
    public string PropertyPath { get; internal set; } = "";

    /// <summary>Adds a value for a <c>{name}</c> placeholder in the error message of the current check.</summary>
    /// <param name="name">The placeholder name, without braces.</param>
    /// <param name="value">The value.</param>
    public void AppendArgument(string name, object? value) => Arguments[name] = value;

    /// <summary>Adds a failure for the property being checked. The message is used as is; the error code is the rule name unless overridden.</summary>
    /// <param name="errorMessage">The error message.</param>
    public void AddFailure(string errorMessage) => AddFailure("", errorMessage);

    /// <summary>Adds a failure for a member of the property being checked, e.g. <c>Quantity</c> gives <c>Lines[2].Quantity</c>.</summary>
    /// <param name="propertyName">The member name relative to the current property; empty for the property itself.</param>
    /// <param name="errorMessage">The error message.</param>
    public void AddFailure(string propertyName, string errorMessage)
    {
        ArgumentNullException.ThrowIfNull(propertyName);
        ArgumentNullException.ThrowIfNull(errorMessage);
        // The rule fills in the error code, attempted value and severity after the check returns.
        Failures.Add(new ValidationFailure(Internal.ExpressionPath.Combine(PropertyPath, propertyName), errorMessage, "", null));
    }
}
