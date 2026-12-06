using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;

namespace We.Validation.Internal;

internal interface IAsyncAware
{
    bool HasAsyncRules { get; }
}

internal abstract class RuleBase<T>
{
    public List<Func<T, bool>> Conditions { get; } = [];

    public abstract bool IsAsync { get; }

    public bool ShouldRun(T instance) => Conditions.TrueForAll(c => c(instance));

    public abstract ValueTask RunAsync(ValidationContext<T> context, bool useAsync, CancellationToken ct);
}

internal sealed class IncludeRule<T>(IValidator<T> validator) : RuleBase<T>
{
    public override bool IsAsync => validator is IAsyncAware { HasAsyncRules: true };

    public override async ValueTask RunAsync(ValidationContext<T> context, bool useAsync, CancellationToken ct)
    {
        var result = useAsync
            ? await validator.ValidateAsync(context.InstanceToValidate, ct).ConfigureAwait(false)
            : validator.Validate(context.InstanceToValidate);
        context.Failures.AddRange(result.Errors);
    }
}

internal sealed class Component<T, TProperty>
{
    public IPropertyValidator<T, TProperty>? Validator { get; init; }
    public IValidator<TProperty>? Child { get; init; }
    public string? Message { get; set; }
    public string? ErrorCode { get; set; }
    public List<Func<T, bool>> Conditions { get; } = [];

    public bool IsAsync => Validator is IAsyncPropertyValidator<T, TProperty> || Child is IAsyncAware { HasAsyncRules: true };
}

internal sealed class PropertyRule<T, TProperty> : RuleBase<T>
{
    private readonly Validator<T> _owner;
    private readonly LambdaExpression _expression;
    private readonly MemberInfo? _member;
    private readonly string _path;
    private readonly Func<T, TProperty>? _getter;
    private readonly Func<T, IEnumerable<TProperty>?>? _collectionGetter;

    public PropertyRule(Validator<T> owner, LambdaExpression expression, Func<T, TProperty>? getter, Func<T, IEnumerable<TProperty>?>? collectionGetter)
    {
        _owner = owner;
        _expression = expression;
        (_path, _member) = ExpressionPath.Parse(expression);
        _getter = getter;
        _collectionGetter = collectionGetter;
    }

    public List<Component<T, TProperty>> Components { get; } = [];
    public CascadeMode? Cascade { get; set; }
    public string? DisplayName { get; set; }
    public bool OmitAttemptedValue { get; set; }

    public override bool IsAsync => Components.Exists(c => c.IsAsync);

    public override async ValueTask RunAsync(ValidationContext<T> context, bool useAsync, CancellationToken ct)
    {
        var instance = context.InstanceToValidate;
        if (_getter is not null)
        {
            await RunComponents(context, _getter(instance), _path, useAsync, ct).ConfigureAwait(false);
            return;
        }
        var items = _collectionGetter!(instance);
        if (items is null) return;
        var index = 0;
        foreach (var item in items)
            await RunComponents(context, item, $"{_path}[{index++}]", useAsync, ct).ConfigureAwait(false);
    }

    private async ValueTask RunComponents(ValidationContext<T> context, TProperty value, string path, bool useAsync, CancellationToken ct)
    {
        var stop = (Cascade ?? _owner.RuleLevelCascadeMode) == CascadeMode.Stop;
        var instance = context.InstanceToValidate;
        foreach (var component in Components)
        {
            if (!component.Conditions.TrueForAll(c => c(instance))) continue;
            bool valid;
            if (component.Child is { } child)
            {
                if (value is null) continue;
                var result = useAsync ? await child.ValidateAsync(value, ct).ConfigureAwait(false) : child.Validate(value);
                foreach (var failure in result.Errors)
                {
                    context.Failures.Add(failure with
                    {
                        PropertyName = Combine(path, failure.PropertyName),
                        AttemptedValue = OmitAttemptedValue ? null : failure.AttemptedValue,
                    });
                }
                valid = result.IsValid;
            }
            else
            {
                var validator = component.Validator!;
                context.PropertyPath = path;
                context.Arguments.Clear();
                valid = useAsync && validator is IAsyncPropertyValidator<T, TProperty> asyncValidator
                    ? await asyncValidator.IsValidAsync(context, value, ct).ConfigureAwait(false)
                    : validator.IsValid(context, value);
                if (!valid) context.Failures.Add(CreateFailure(context, component, validator, value, path));
            }
            if (!valid && stop) break;
        }
    }

    private ValidationFailure CreateFailure(ValidationContext<T> context, Component<T, TProperty> component, IPropertyValidator<T, TProperty> validator, TProperty value, string path)
    {
        var options = ValidatorOptions.Global;
        var displayName = DisplayName
            ?? options.DisplayNameResolver?.Invoke(typeof(T), _member, _expression)
            ?? (path.Length > 0 ? path : "Value");
        var args = context.Arguments;
        args["PropertyName"] = displayName;
        args["PropertyValue"] = value;
        args["PropertyPath"] = path;
        var template = component.Message ?? options.LanguageManager.GetString(validator.Name);
        return new ValidationFailure(path, MessageFormatter.Format(template, args), component.ErrorCode ?? validator.Name, OmitAttemptedValue ? null : value);
    }

    private static string Combine(string prefix, string name) =>
        prefix.Length == 0 ? name : name.Length == 0 ? prefix : name[0] == '[' ? prefix + name : prefix + "." + name;
}

internal sealed class RuleBuilder<T, TProperty>(PropertyRule<T, TProperty> rule) : IRuleBuilderInitial<T, TProperty>, IRuleBuilderOptions<T, TProperty>
{
    private Component<T, TProperty> Last => rule.Components.Count > 0
        ? rule.Components[^1]
        : throw new InvalidOperationException("Add a rule (e.g. NotEmpty()) before calling a modifier.");

    public IRuleBuilderOptions<T, TProperty> SetValidator(IPropertyValidator<T, TProperty> validator)
    {
        ArgumentNullException.ThrowIfNull(validator);
        rule.Components.Add(new Component<T, TProperty> { Validator = validator });
        return this;
    }

    public IRuleBuilderOptions<T, TProperty> AddChild(IValidator<TProperty> validator)
    {
        rule.Components.Add(new Component<T, TProperty> { Child = validator });
        return this;
    }

    public IRuleBuilderInitial<T, TProperty> Cascade(CascadeMode cascadeMode)
    {
        rule.Cascade = cascadeMode;
        return this;
    }

    public IRuleBuilderOptions<T, TProperty> WithMessage(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        Last.Message = message;
        return this;
    }

    public IRuleBuilderOptions<T, TProperty> WithErrorCode(string errorCode)
    {
        ArgumentNullException.ThrowIfNull(errorCode);
        Last.ErrorCode = errorCode;
        return this;
    }

    public IRuleBuilderOptions<T, TProperty> WithName(string displayName)
    {
        ArgumentNullException.ThrowIfNull(displayName);
        rule.DisplayName = displayName;
        return this;
    }

    public IRuleBuilderOptions<T, TProperty> When(Func<T, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        foreach (var component in rule.Components) component.Conditions.Add(predicate);
        return this;
    }

    public IRuleBuilderOptions<T, TProperty> Unless(Func<T, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return When(x => !predicate(x));
    }

    public IRuleBuilderOptions<T, TProperty> OmitAttemptedValue()
    {
        rule.OmitAttemptedValue = true;
        return this;
    }
}

internal sealed class PredicateValidator<T, TProperty>(string name, Func<ValidationContext<T>, TProperty, bool> predicate) : IPropertyValidator<T, TProperty>
{
    public string Name => name;

    public bool IsValid(ValidationContext<T> context, TProperty value) => predicate(context, value);
}

internal sealed class AsyncPredicateValidator<T, TProperty>(string name, Func<ValidationContext<T>, TProperty, CancellationToken, Task<bool>> predicate)
    : IAsyncPropertyValidator<T, TProperty>
{
    public string Name => name;

    // Validator<T>.Validate refuses to run when an asynchronous check exists, so this is never reached through it.
    public bool IsValid(ValidationContext<T> context, TProperty value) =>
        throw new InvalidOperationException($"'{name}' is asynchronous. Call ValidateAsync instead of Validate.");

    public Task<bool> IsValidAsync(ValidationContext<T> context, TProperty value, CancellationToken cancellationToken) =>
        predicate(context, value, cancellationToken);
}

internal static class ExpressionPath
{
    public static (string Path, MemberInfo? Member) Parse(LambdaExpression expression)
    {
        var names = new List<string>();
        MemberInfo? member = null;
        var node = Strip(expression.Body);
        while (node is MemberExpression m)
        {
            names.Add(m.Member.Name);
            member ??= m.Member;
            node = Strip(m.Expression);
        }
        if (node is not ParameterExpression) return ("", null);
        names.Reverse();
        return (string.Join(".", names), member);
    }

    private static Expression? Strip(Expression? node)
    {
        while (node is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked or ExpressionType.TypeAs } u) node = u.Operand;
        return node;
    }
}

internal static class MessageFormatter
{
    public static string Format(string template, IReadOnlyDictionary<string, object?> args)
    {
        var sb = new StringBuilder(template.Length + 32);
        var i = 0;
        while (i < template.Length)
        {
            var open = template.IndexOf('{', i);
            var close = open < 0 ? -1 : template.IndexOf('}', open + 1);
            if (close < 0)
            {
                sb.Append(template, i, template.Length - i);
                break;
            }
            sb.Append(template, i, open - i);
            if (args.TryGetValue(template.Substring(open + 1, close - open - 1), out var value))
                sb.Append(value is IFormattable f ? f.ToString(null, CultureInfo.CurrentCulture) : value?.ToString());
            else
                sb.Append(template, open, close - open + 1);
            i = close + 1;
        }
        return sb.ToString();
    }
}
