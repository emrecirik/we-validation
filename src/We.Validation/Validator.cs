using System.Linq.Expressions;
using We.Validation.Internal;

namespace We.Validation;

/// <summary>Base class for validators: declare rules in the constructor with <see cref="RuleFor{TProperty}"/>.</summary>
/// <typeparam name="T">The validated type.</typeparam>
public abstract class Validator<T> : IValidator<T>, IAsyncAware
{
    private readonly List<RuleBase<T>> _rules = [];
    private bool? _hasAsyncRules;
    private bool _computingAsync;

    /// <summary>The default cascade mode for rules that do not call <c>Cascade</c>. <see cref="CascadeMode.Continue"/> by default.</summary>
    public CascadeMode RuleLevelCascadeMode { get; set; } = CascadeMode.Continue;

    bool IAsyncAware.HasAsyncRules
    {
        get
        {
            lock (_rules)
            {
                if (_hasAsyncRules is bool known) return known;
                if (_computingAsync) return false; // a validator that references itself (tree structures)
                _computingAsync = true;
                try { return (_hasAsyncRules = _rules.Exists(r => r.IsAsync)).Value; }
                finally { _computingAsync = false; }
            }
        }
    }

    /// <summary>Starts a rule for a property. Nested members (<c>x =&gt; x.Customer.Code</c>) produce the path <c>Customer.Code</c>.</summary>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="expression">The property selector.</param>
    /// <returns>The rule builder.</returns>
    protected IRuleBuilderInitial<T, TProperty> RuleFor<TProperty>(Expression<Func<T, TProperty>> expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        var rule = new PropertyRule<T, TProperty>(this, expression, expression.Compile(), null);
        _rules.Add(rule);
        return new RuleBuilder<T, TProperty>(rule);
    }

    /// <summary>Starts a rule applied to every element of a collection, with paths like <c>Lines[2]</c>. A <see langword="null"/> collection is skipped.</summary>
    /// <typeparam name="TElement">The element type.</typeparam>
    /// <param name="expression">The collection selector.</param>
    /// <returns>The rule builder for the elements.</returns>
    protected IRuleBuilderInitial<T, TElement> RuleForEach<TElement>(Expression<Func<T, IEnumerable<TElement>?>> expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        var rule = new PropertyRule<T, TElement>(this, expression, null, expression.Compile());
        _rules.Add(rule);
        return new RuleBuilder<T, TElement>(rule);
    }

    /// <summary>Runs the rules declared inside <paramref name="rules"/> only when <paramref name="predicate"/> is <see langword="true"/>.</summary>
    /// <param name="predicate">The condition on the validated instance.</param>
    /// <param name="rules">Declares the conditional rules.</param>
    protected void When(Func<T, bool> predicate, Action rules)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        ArgumentNullException.ThrowIfNull(rules);
        var start = _rules.Count;
        rules();
        for (var i = start; i < _rules.Count; i++) _rules[i].Conditions.Add(predicate);
    }

    /// <summary>Runs the rules declared inside <paramref name="rules"/> only when <paramref name="predicate"/> is <see langword="false"/>.</summary>
    /// <param name="predicate">The condition on the validated instance.</param>
    /// <param name="rules">Declares the conditional rules.</param>
    protected void Unless(Func<T, bool> predicate, Action rules)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        When(x => !predicate(x), rules);
    }

    /// <summary>
    /// Puts the rules declared inside <paramref name="rules"/> into the named rule set. They run only when the rule set is selected with
    /// <see cref="ValidatorExtensions.Validate{T}(IValidator{T}, T, Action{ValidationStrategy})"/>; a plain <c>Validate</c> runs only the
    /// rules outside every rule set. <paramref name="ruleSetName"/> may list several names separated by commas.
    /// </summary>
    /// <param name="ruleSetName">The rule set name, e.g. <c>Create</c>, or <c>Create,Update</c>.</param>
    /// <param name="rules">Declares the rules of the rule set.</param>
    protected void RuleSet(string ruleSetName, Action rules)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ruleSetName);
        ArgumentNullException.ThrowIfNull(rules);
        var names = ruleSetName.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var start = _rules.Count;
        rules();
        for (var i = start; i < _rules.Count; i++) (_rules[i].RuleSets ??= []).AddRange(names);
    }

    /// <summary>Runs every rule of <paramref name="other"/> as part of this validator, with the same rule set selection.</summary>
    /// <param name="other">The validator to include.</param>
    protected void Include(IValidator<T> other)
    {
        ArgumentNullException.ThrowIfNull(other);
        _rules.Add(new IncludeRule<T>(other));
    }

    /// <inheritdoc />
    public bool CanValidate(Type t) => typeof(T).IsAssignableFrom(t);

    /// <inheritdoc />
    public ValidationResult Validate(T instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        if (((IAsyncAware)this).HasAsyncRules)
            throw new InvalidOperationException($"Validator '{GetType().Name}' contains asynchronous rules. Call ValidateAsync instead of Validate.");
        // Without asynchronous rules nothing awaits, so the ValueTask has already completed.
        return ValidateCore(instance, RuleSetSelector.Default, false, default).GetAwaiter().GetResult();
    }

    /// <inheritdoc />
    public Task<ValidationResult> ValidateAsync(T instance, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(instance);
        return ValidateCore(instance, RuleSetSelector.Default, true, cancellationToken).AsTask();
    }

    /// <inheritdoc />
    public Task<ValidationResult> ValidateAsync(object instance, CancellationToken ct = default) => instance switch
    {
        null => throw new ArgumentNullException(nameof(instance)),
        T typed => ValidateAsync(typed, ct),
        _ => throw new ArgumentException($"Validator for '{typeof(T).Name}' cannot validate '{instance.GetType().Name}'.", nameof(instance)),
    };

    internal ValidationResult ValidateWith(T instance, RuleSetSelector selector)
    {
        ArgumentNullException.ThrowIfNull(instance);
        if (((IAsyncAware)this).HasAsyncRules)
            throw new InvalidOperationException($"Validator '{GetType().Name}' contains asynchronous rules. Call ValidateAsync instead of Validate.");
        return ValidateCore(instance, selector, false, default).GetAwaiter().GetResult();
    }

    internal async ValueTask<ValidationResult> ValidateCore(T instance, RuleSetSelector selector, bool useAsync, CancellationToken ct)
    {
        var context = new ValidationContext<T>(instance, selector);
        foreach (var rule in _rules)
        {
            ct.ThrowIfCancellationRequested();
            if (selector.Matches(rule) && rule.ShouldRun(instance)) await rule.RunAsync(context, useAsync, ct).ConfigureAwait(false);
        }
        return new ValidationResult(context.Failures);
    }
}

/// <summary>A validator whose rules are declared from outside, e.g. in <c>ChildRules</c> or in tests.</summary>
/// <typeparam name="T">The validated type.</typeparam>
public class InlineValidator<T> : Validator<T>
{
    /// <inheritdoc cref="Validator{T}.RuleFor{TProperty}"/>
    public new IRuleBuilderInitial<T, TProperty> RuleFor<TProperty>(Expression<Func<T, TProperty>> expression) => base.RuleFor(expression);

    /// <inheritdoc cref="Validator{T}.RuleForEach{TElement}"/>
    public new IRuleBuilderInitial<T, TElement> RuleForEach<TElement>(Expression<Func<T, IEnumerable<TElement>?>> expression) => base.RuleForEach(expression);

    /// <inheritdoc cref="Validator{T}.When"/>
    public new void When(Func<T, bool> predicate, Action rules) => base.When(predicate, rules);

    /// <inheritdoc cref="Validator{T}.Unless"/>
    public new void Unless(Func<T, bool> predicate, Action rules) => base.Unless(predicate, rules);

    /// <inheritdoc cref="Validator{T}.Include"/>
    public new void Include(IValidator<T> other) => base.Include(other);

    /// <inheritdoc cref="Validator{T}.RuleSet"/>
    public new void RuleSet(string ruleSetName, Action rules) => base.RuleSet(ruleSetName, rules);
}

/// <summary>Convenience methods for validators.</summary>
public static class ValidatorExtensions
{
    /// <summary>Validates <paramref name="instance"/> and throws <see cref="ValidationException"/> when it is invalid.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <param name="validator">The validator.</param>
    /// <param name="instance">The object to validate.</param>
    /// <param name="ct">Cancels the validation.</param>
    /// <exception cref="ValidationException">The instance is invalid.</exception>
    public static async Task ValidateAndThrowAsync<T>(this IValidator<T> validator, T instance, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(validator);
        var result = await validator.ValidateAsync(instance, ct).ConfigureAwait(false);
        if (!result.IsValid) throw new ValidationException(result.Errors);
    }

    /// <summary>Validates <paramref name="instance"/> with the rule sets chosen in <paramref name="options"/>, e.g. <c>o =&gt; o.IncludeRuleSets("Create")</c>.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <param name="validator">The validator; must derive from <see cref="Validator{T}"/>.</param>
    /// <param name="instance">The object to validate.</param>
    /// <param name="options">Chooses the rule sets.</param>
    /// <returns>The validation result.</returns>
    /// <exception cref="InvalidOperationException">The validator contains asynchronous rules; use <c>ValidateAsync</c>.</exception>
    /// <exception cref="NotSupportedException"><paramref name="validator"/> does not derive from <see cref="Validator{T}"/>.</exception>
    public static ValidationResult Validate<T>(this IValidator<T> validator, T instance, Action<ValidationStrategy> options) =>
        AsValidator(validator).ValidateWith(instance, Strategy(options));

    /// <summary>Validates <paramref name="instance"/> asynchronously with the rule sets chosen in <paramref name="options"/>.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <param name="validator">The validator; must derive from <see cref="Validator{T}"/>.</param>
    /// <param name="instance">The object to validate.</param>
    /// <param name="options">Chooses the rule sets.</param>
    /// <param name="ct">Cancels the validation.</param>
    /// <returns>The validation result.</returns>
    /// <exception cref="NotSupportedException"><paramref name="validator"/> does not derive from <see cref="Validator{T}"/>.</exception>
    public static Task<ValidationResult> ValidateAsync<T>(this IValidator<T> validator, T instance, Action<ValidationStrategy> options, CancellationToken ct = default)
    {
        var typed = AsValidator(validator);
        ArgumentNullException.ThrowIfNull(instance);
        return typed.ValidateCore(instance, Strategy(options), true, ct).AsTask();
    }

    private static Validator<T> AsValidator<T>(IValidator<T> validator)
    {
        ArgumentNullException.ThrowIfNull(validator);
        return validator as Validator<T> ?? throw new NotSupportedException($"Rule sets need a validator derived from Validator<T>; '{validator.GetType().Name}' is not.");
    }

    private static RuleSetSelector Strategy(Action<ValidationStrategy> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var strategy = new ValidationStrategy();
        options(strategy);
        return strategy.ToSelector();
    }

    /// <summary>Validates <paramref name="instance"/> synchronously and throws <see cref="ValidationException"/> when it is invalid.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <param name="validator">The validator.</param>
    /// <param name="instance">The object to validate.</param>
    /// <exception cref="ValidationException">The instance is invalid.</exception>
    public static void ValidateAndThrow<T>(this IValidator<T> validator, T instance)
    {
        ArgumentNullException.ThrowIfNull(validator);
        var result = validator.Validate(instance);
        if (!result.IsValid) throw new ValidationException(result.Errors);
    }
}
