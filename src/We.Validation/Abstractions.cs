using System.Globalization;

namespace We.Validation;

/// <summary>Non-generic validator, used where the validated type is only known at run time.</summary>
public interface IValidator
{
    /// <summary>Returns <see langword="true"/> when this validator can validate instances of <paramref name="t"/>.</summary>
    /// <param name="t">The type to check.</param>
    bool CanValidate(Type t);

    /// <summary>Validates <paramref name="instance"/>, running synchronous and asynchronous rules.</summary>
    /// <param name="instance">The object to validate; must be assignable to the validator's type.</param>
    /// <param name="ct">Cancels the validation.</param>
    /// <returns>The validation result.</returns>
    Task<ValidationResult> ValidateAsync(object instance, CancellationToken ct = default);
}

/// <summary>Validates instances of <typeparamref name="T"/>.</summary>
/// <typeparam name="T">The validated type.</typeparam>
public interface IValidator<in T> : IValidator
{
    /// <summary>Validates <paramref name="instance"/> synchronously.</summary>
    /// <param name="instance">The object to validate.</param>
    /// <returns>The validation result.</returns>
    /// <exception cref="InvalidOperationException">The validator contains asynchronous rules; use <see cref="ValidateAsync(T, CancellationToken)"/>.</exception>
    ValidationResult Validate(T instance);

    /// <summary>Validates <paramref name="instance"/>, running synchronous and asynchronous rules.</summary>
    /// <param name="instance">The object to validate.</param>
    /// <param name="cancellationToken">Cancels the validation.</param>
    /// <returns>The validation result.</returns>
    Task<ValidationResult> ValidateAsync(T instance, CancellationToken cancellationToken = default);
}

/// <summary>Whether the remaining checks of a rule run after one of them fails.</summary>
public enum CascadeMode
{
    /// <summary>Run every check of the rule and report every failure.</summary>
    Continue,

    /// <summary>Stop the rule at its first failure.</summary>
    Stop,
}

/// <summary>How serious a failure is. Every failure makes the result invalid; the severity lets callers treat warnings differently.</summary>
public enum Severity
{
    /// <summary>An error (the default).</summary>
    Error,

    /// <summary>A warning.</summary>
    Warning,

    /// <summary>Information.</summary>
    Info,
}

/// <summary>A single check on a property value. Implement it to write a reusable custom rule.</summary>
/// <typeparam name="T">The validated (root) type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
public interface IPropertyValidator<T, in TProperty>
{
    /// <summary>The rule key: the default error code and the key looked up in <see cref="ILanguageManager"/>.</summary>
    string Name { get; }

    /// <summary>Checks <paramref name="value"/>. Add message placeholders with <see cref="ValidationContext{T}.AppendArgument"/>.</summary>
    /// <param name="context">The validation context.</param>
    /// <param name="value">The property value.</param>
    /// <returns><see langword="true"/> when the value is valid.</returns>
    bool IsValid(ValidationContext<T> context, TProperty value);
}

/// <summary>A check that needs asynchronous work (a database lookup, a remote call).</summary>
/// <typeparam name="T">The validated (root) type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
public interface IAsyncPropertyValidator<T, in TProperty> : IPropertyValidator<T, TProperty>
{
    /// <summary>Checks <paramref name="value"/> asynchronously.</summary>
    /// <param name="context">The validation context.</param>
    /// <param name="value">The property value.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns><see langword="true"/> when the value is valid.</returns>
    Task<bool> IsValidAsync(ValidationContext<T> context, TProperty value, CancellationToken cancellationToken);
}

/// <summary>Builds the checks of one rule. Built-in and custom rules are extension methods on this interface.</summary>
/// <typeparam name="T">The validated type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
public interface IRuleBuilder<T, out TProperty>
{
    /// <summary>Adds a check to the rule.</summary>
    /// <param name="validator">The check.</param>
    /// <returns>Options for the added check.</returns>
    IRuleBuilderOptions<T, TProperty> SetValidator(IPropertyValidator<T, TProperty> validator);
}

/// <summary>The rule builder returned by <c>RuleFor</c> / <c>RuleForEach</c>, before any check is added.</summary>
/// <typeparam name="T">The validated type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
public interface IRuleBuilderInitial<T, out TProperty> : IRuleBuilder<T, TProperty>
{
    /// <summary>Sets the cascade mode of this rule, overriding <see cref="Validator{T}.RuleLevelCascadeMode"/>.</summary>
    /// <param name="cascadeMode">The cascade mode.</param>
    /// <returns>This builder.</returns>
    IRuleBuilderInitial<T, TProperty> Cascade(CascadeMode cascadeMode);
}

/// <summary>Modifiers for the check that was just added.</summary>
/// <typeparam name="T">The validated type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
public interface IRuleBuilderOptions<T, out TProperty> : IRuleBuilder<T, TProperty>
{
    /// <summary>Replaces the error message of the last check. Placeholders such as <c>{PropertyName}</c> and <c>{PropertyValue}</c> are filled in.</summary>
    /// <param name="message">The message template.</param>
    /// <returns>This builder.</returns>
    IRuleBuilderOptions<T, TProperty> WithMessage(string message);

    /// <summary>Replaces the error code of the last check (the rule name by default).</summary>
    /// <param name="errorCode">The error code.</param>
    /// <returns>This builder.</returns>
    IRuleBuilderOptions<T, TProperty> WithErrorCode(string errorCode);

    /// <summary>Sets the display name used for <c>{PropertyName}</c> in every message of this rule.</summary>
    /// <param name="displayName">The display name.</param>
    /// <returns>This builder.</returns>
    IRuleBuilderOptions<T, TProperty> WithName(string displayName);

    /// <summary>Runs every check added so far to this rule only when <paramref name="predicate"/> is <see langword="true"/>.</summary>
    /// <param name="predicate">The condition on the validated instance.</param>
    /// <returns>This builder.</returns>
    IRuleBuilderOptions<T, TProperty> When(Func<T, bool> predicate);

    /// <summary>Runs every check added so far to this rule only when <paramref name="predicate"/> is <see langword="false"/>.</summary>
    /// <param name="predicate">The condition on the validated instance.</param>
    /// <returns>This builder.</returns>
    IRuleBuilderOptions<T, TProperty> Unless(Func<T, bool> predicate);

    /// <summary>Leaves <see cref="ValidationFailure.AttemptedValue"/> <see langword="null"/> for every failure of this rule (use it for passwords and other secrets).</summary>
    /// <returns>This builder.</returns>
    IRuleBuilderOptions<T, TProperty> OmitAttemptedValue();
}

/// <summary>Supplies message templates for rule keys.</summary>
public interface ILanguageManager
{
    /// <summary>Returns the message template for <paramref name="ruleKey"/>.</summary>
    /// <param name="ruleKey">The rule key, e.g. <c>NotEmpty</c>.</param>
    /// <param name="culture">The culture; <see cref="CultureInfo.CurrentUICulture"/> when <see langword="null"/>.</param>
    /// <returns>The message template.</returns>
    string GetString(string ruleKey, CultureInfo? culture = null);
}
