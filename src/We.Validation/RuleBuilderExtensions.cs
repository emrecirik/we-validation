using System.Collections;
using System.Text.RegularExpressions;
using We.Validation.Internal;

namespace We.Validation;

/// <summary>
/// The built-in rules. Each one is an extension method on <see cref="IRuleBuilder{T, TProperty}"/>; write your own the same way,
/// with <see cref="Must{T, TProperty}(IRuleBuilder{T, TProperty}, Func{TProperty, bool})"/> or
/// <see cref="IRuleBuilder{T, TProperty}.SetValidator"/>.
/// Rules other than <c>NotNull</c>, <c>NotEmpty</c>, <c>Equal</c> and <c>Must</c> treat a <see langword="null"/> value as valid.
/// </summary>
public static class RuleBuilderExtensions
{
    private static IRuleBuilderOptions<T, TProperty> Add<T, TProperty>(IRuleBuilder<T, TProperty> builder, string name, Func<ValidationContext<T>, TProperty, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.SetValidator(new PredicateValidator<T, TProperty>(name, predicate));
    }

    /// <summary>Fails when the value is <see langword="null"/>.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, TProperty> NotNull<T, TProperty>(this IRuleBuilder<T, TProperty> builder) =>
        Add(builder, "NotNull", static (_, v) => v is not null);

    /// <summary>Fails when the value is not <see langword="null"/>.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, TProperty> Null<T, TProperty>(this IRuleBuilder<T, TProperty> builder) =>
        Add(builder, "Null", static (_, v) => v is null);

    /// <summary>Fails when the value is <see langword="null"/>, a blank string, an empty collection or the type's default (0, <see cref="Guid.Empty"/>, …).</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, TProperty> NotEmpty<T, TProperty>(this IRuleBuilder<T, TProperty> builder) =>
        Add(builder, "NotEmpty", static (_, v) => !IsEmpty(v));

    /// <summary>Fails unless the value is <see langword="null"/>, a blank string, an empty collection or the type's default.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, TProperty> Empty<T, TProperty>(this IRuleBuilder<T, TProperty> builder) =>
        Add(builder, "Empty", static (_, v) => IsEmpty(v));

    /// <summary>Fails unless the value equals <paramref name="valueToCompare"/>. Placeholder: <c>{ComparisonValue}</c>.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="valueToCompare">The expected value.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, TProperty> Equal<T, TProperty>(this IRuleBuilder<T, TProperty> builder, TProperty valueToCompare) =>
        Add(builder, "Equal", (ctx, v) => EqualityComparer<TProperty>.Default.Equals(v, valueToCompare) || Fail(ctx, "ComparisonValue", valueToCompare));

    /// <summary>Fails when the value equals <paramref name="valueToCompare"/>. Placeholder: <c>{ComparisonValue}</c>.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="valueToCompare">The forbidden value.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, TProperty> NotEqual<T, TProperty>(this IRuleBuilder<T, TProperty> builder, TProperty valueToCompare) =>
        Add(builder, "NotEqual", (ctx, v) => !EqualityComparer<TProperty>.Default.Equals(v, valueToCompare) || Fail(ctx, "ComparisonValue", valueToCompare));

    /// <summary>Fails when the string length is outside <paramref name="min"/>..<paramref name="max"/>. Placeholders: <c>{MinLength}</c>, <c>{MaxLength}</c>, <c>{TotalLength}</c>.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="min">The minimum length.</param>
    /// <param name="max">The maximum length.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, string?> Length<T>(this IRuleBuilder<T, string?> builder, int min, int max)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(min);
        ArgumentOutOfRangeException.ThrowIfLessThan(max, min);
        return Add(builder, "Length", (ctx, v) => v is null || (v.Length >= min && v.Length <= max) || FailLength(ctx, v, min, max));
    }

    /// <summary>Fails when the string is shorter than <paramref name="min"/>. Placeholders: <c>{MinLength}</c>, <c>{TotalLength}</c>.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="min">The minimum length.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, string?> MinimumLength<T>(this IRuleBuilder<T, string?> builder, int min)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(min);
        return Add(builder, "MinimumLength", (ctx, v) => v is null || v.Length >= min || FailLength(ctx, v, min, -1));
    }

    /// <summary>Fails when the string is longer than <paramref name="max"/>. Placeholders: <c>{MaxLength}</c>, <c>{TotalLength}</c>.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="max">The maximum length.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, string?> MaximumLength<T>(this IRuleBuilder<T, string?> builder, int max)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(max);
        return Add(builder, "MaximumLength", (ctx, v) => v is null || v.Length <= max || FailLength(ctx, v, -1, max));
    }

    /// <summary>Fails when the string does not match <paramref name="regex"/>. Placeholder: <c>{RegularExpression}</c>.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="regex">The regular expression.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, string?> Matches<T>(this IRuleBuilder<T, string?> builder, Regex regex)
    {
        ArgumentNullException.ThrowIfNull(regex);
        return Add(builder, "Matches", (ctx, v) => v is null || regex.IsMatch(v) || Fail(ctx, "RegularExpression", regex.ToString()));
    }

    /// <summary>Fails when the string does not match <paramref name="pattern"/>. Placeholder: <c>{RegularExpression}</c>.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="pattern">The regular expression pattern.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, string?> Matches<T>(this IRuleBuilder<T, string?> builder, string pattern) =>
        builder.Matches(new Regex(pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2)));

    /// <summary>Fails unless the string has exactly one <c>@</c> with text on both sides (the same loose check browsers and ASP.NET Core use).</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, string?> EmailAddress<T>(this IRuleBuilder<T, string?> builder) =>
        Add(builder, "EmailAddress", static (_, v) =>
        {
            if (v is null) return true;
            var at = v.IndexOf('@');
            return at > 0 && at == v.LastIndexOf('@') && at < v.Length - 1;
        });

    /// <summary>Fails unless the value is greater than <paramref name="valueToCompare"/>. Placeholder: <c>{ComparisonValue}</c>.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type; must be comparable (<see cref="IComparable{T}"/> or <see cref="IComparable"/>).</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="valueToCompare">The exclusive lower bound.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, TProperty> GreaterThan<T, TProperty>(this IRuleBuilder<T, TProperty> builder, TProperty valueToCompare) =>
        Compare(builder, "GreaterThan", valueToCompare, c => c > 0);

    /// <summary>Fails unless the value is greater than or equal to <paramref name="valueToCompare"/>. Placeholder: <c>{ComparisonValue}</c>.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type; must be comparable.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="valueToCompare">The inclusive lower bound.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, TProperty> GreaterThanOrEqualTo<T, TProperty>(this IRuleBuilder<T, TProperty> builder, TProperty valueToCompare) =>
        Compare(builder, "GreaterThanOrEqualTo", valueToCompare, c => c >= 0);

    /// <summary>Fails unless the value is less than <paramref name="valueToCompare"/>. Placeholder: <c>{ComparisonValue}</c>.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type; must be comparable.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="valueToCompare">The exclusive upper bound.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, TProperty> LessThan<T, TProperty>(this IRuleBuilder<T, TProperty> builder, TProperty valueToCompare) =>
        Compare(builder, "LessThan", valueToCompare, c => c < 0);

    /// <summary>Fails unless the value is less than or equal to <paramref name="valueToCompare"/>. Placeholder: <c>{ComparisonValue}</c>.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type; must be comparable.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="valueToCompare">The inclusive upper bound.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, TProperty> LessThanOrEqualTo<T, TProperty>(this IRuleBuilder<T, TProperty> builder, TProperty valueToCompare) =>
        Compare(builder, "LessThanOrEqualTo", valueToCompare, c => c <= 0);

    /// <summary>Fails when the value is outside <paramref name="from"/>..<paramref name="to"/>, bounds included. Placeholders: <c>{From}</c>, <c>{To}</c>.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type; must be comparable.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="from">The inclusive lower bound.</param>
    /// <param name="to">The inclusive upper bound.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, TProperty> InclusiveBetween<T, TProperty>(this IRuleBuilder<T, TProperty> builder, TProperty from, TProperty to) =>
        Between(builder, "InclusiveBetween", from, to, (lo, hi) => lo >= 0 && hi <= 0);

    /// <summary>Fails when the value is outside <paramref name="from"/>..<paramref name="to"/> or equal to a bound. Placeholders: <c>{From}</c>, <c>{To}</c>.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type; must be comparable.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="from">The exclusive lower bound.</param>
    /// <param name="to">The exclusive upper bound.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, TProperty> ExclusiveBetween<T, TProperty>(this IRuleBuilder<T, TProperty> builder, TProperty from, TProperty to) =>
        Between(builder, "ExclusiveBetween", from, to, (lo, hi) => lo > 0 && hi < 0);

    /// <summary>
    /// Fails when the decimal has more than <paramref name="precision"/> digits in total or more than <paramref name="scale"/> decimals
    /// (so at most <c>precision - scale</c> integer digits, like SQL <c>decimal(precision, scale)</c>).
    /// Placeholders: <c>{ExpectedPrecision}</c>, <c>{ExpectedScale}</c>, <c>{Digits}</c>, <c>{ActualScale}</c>.
    /// </summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="precision">The maximum number of digits.</param>
    /// <param name="scale">The maximum number of decimals.</param>
    /// <param name="ignoreTrailingZeros">When <see langword="true"/>, <c>1.500</c> counts as <c>1.5</c>.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, decimal> PrecisionScale<T>(this IRuleBuilder<T, decimal> builder, int precision, int scale, bool ignoreTrailingZeros)
    {
        CheckPrecisionScale(precision, scale);
        return Add(builder, "PrecisionScale", (ctx, v) => IsWithinPrecisionScale(ctx, v, precision, scale, ignoreTrailingZeros));
    }

    /// <inheritdoc cref="PrecisionScale{T}(IRuleBuilder{T, decimal}, int, int, bool)"/>
    public static IRuleBuilderOptions<T, decimal?> PrecisionScale<T>(this IRuleBuilder<T, decimal?> builder, int precision, int scale, bool ignoreTrailingZeros)
    {
        CheckPrecisionScale(precision, scale);
        return Add(builder, "PrecisionScale", (ctx, v) => v is null || IsWithinPrecisionScale(ctx, v.Value, precision, scale, ignoreTrailingZeros));
    }

    /// <summary>Fails when the enum value is not one of the defined members (for <c>[Flags]</c> enums: not a combination of them).</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">An enum or nullable enum type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <returns>Options for the check.</returns>
    /// <exception cref="ArgumentException"><typeparamref name="TProperty"/> is not an enum.</exception>
    public static IRuleBuilderOptions<T, TProperty> IsInEnum<T, TProperty>(this IRuleBuilder<T, TProperty> builder)
    {
        var enumType = Nullable.GetUnderlyingType(typeof(TProperty)) ?? typeof(TProperty);
        if (!enumType.IsEnum) throw new ArgumentException($"IsInEnum requires an enum property; '{typeof(TProperty).Name}' is not one.", nameof(builder));
        var values = Enum.GetValues(enumType).Cast<object>().ToArray();
        if (enumType.IsDefined(typeof(FlagsAttribute), false))
        {
            var mask = values.Aggregate(0UL, (m, v) => m | ToBits(v));
            return Add(builder, "IsInEnum", (_, v) => v is null || (ToBits(v) & ~mask) == 0);
        }
        var defined = values.ToHashSet();
        return Add(builder, "IsInEnum", (_, v) => v is null || defined.Contains(v));
    }

    /// <summary>Fails when <paramref name="predicate"/> returns <see langword="false"/>.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="predicate">The condition on the property value.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, TProperty> Must<T, TProperty>(this IRuleBuilder<T, TProperty> builder, Func<TProperty, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return Add(builder, "Must", (_, v) => predicate(v));
    }

    /// <summary>Fails when <paramref name="predicate"/> returns <see langword="false"/>; the predicate also gets the validated instance.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="predicate">The condition on the instance and the property value.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, TProperty> Must<T, TProperty>(this IRuleBuilder<T, TProperty> builder, Func<T, TProperty, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return Add(builder, "Must", (ctx, v) => predicate(ctx.InstanceToValidate, v));
    }

    /// <summary>Fails when the asynchronous <paramref name="predicate"/> returns <see langword="false"/>. The validator then requires <c>ValidateAsync</c>.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="predicate">The asynchronous condition on the property value.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, TProperty> MustAsync<T, TProperty>(this IRuleBuilder<T, TProperty> builder, Func<TProperty, CancellationToken, Task<bool>> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return builder.MustAsync((_, v, ct) => predicate(v, ct));
    }

    /// <summary>Fails when the asynchronous <paramref name="predicate"/> returns <see langword="false"/>; the predicate also gets the validated instance.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="predicate">The asynchronous condition on the instance and the property value.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, TProperty> MustAsync<T, TProperty>(this IRuleBuilder<T, TProperty> builder, Func<T, TProperty, CancellationToken, Task<bool>> predicate)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(predicate);
        return builder.SetValidator(new AsyncPredicateValidator<T, TProperty>("MustAsync", (ctx, v, ct) => predicate(ctx.InstanceToValidate, v, ct)));
    }

    /// <summary>Validates the property value with another validator; failures get the property path as prefix (<c>Customer.Code</c>, <c>Lines[2].Quantity</c>). A <see langword="null"/> value is skipped.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="validator">The validator for the property type.</param>
    /// <returns>Options for the check.</returns>
    /// <exception cref="NotSupportedException"><paramref name="builder"/> was not created by <c>RuleFor</c> / <c>RuleForEach</c> for <typeparamref name="TProperty"/>.</exception>
    public static IRuleBuilderOptions<T, TProperty?> SetValidator<T, TProperty>(this IRuleBuilder<T, TProperty?> builder, IValidator<TProperty> validator)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(validator);
        // TProperty? is the same runtime type as TProperty here (unconstrained generic), so the builder is a RuleBuilder<T, TProperty>.
        return builder is RuleBuilder<T, TProperty> rb
            ? rb.AddChild(validator)
            : throw new NotSupportedException($"SetValidator needs a rule for '{typeof(TProperty).Name}' created by RuleFor or RuleForEach.");
    }

    /// <summary>Validates the property value with rules declared inline; failures get the property path as prefix. A <see langword="null"/> value is skipped.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="action">Declares the rules on an <see cref="InlineValidator{T}"/>.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, TProperty?> ChildRules<T, TProperty>(this IRuleBuilder<T, TProperty?> builder, Action<InlineValidator<TProperty>> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        var validator = new InlineValidator<TProperty>();
        action(validator);
        return builder.SetValidator(validator);
    }

    /// <summary>
    /// Runs <paramref name="action"/>, which reports any number of failures with <see cref="ValidationContext{T}.AddFailure(string)"/>.
    /// The rule fails when at least one failure is added; the error code is <c>Custom</c> unless overridden.
    /// </summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="action">The check; gets the property value and the validation context.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, TProperty> Custom<T, TProperty>(this IRuleBuilder<T, TProperty> builder, Action<TProperty, ValidationContext<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return Add(builder, "Custom", (ctx, v) =>
        {
            action(v, ctx);
            return true;
        });
    }

    /// <summary>Fails unless the string is a card number that passes the Luhn check (13–19 digits; spaces and dashes are ignored).</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, string?> CreditCard<T>(this IRuleBuilder<T, string?> builder) =>
        Add(builder, "CreditCard", static (_, v) =>
        {
            if (v is null) return true;
            var digits = v.Replace(" ", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal);
            if (digits.Length is < 13 or > 19 || !digits.All(char.IsAsciiDigit)) return false;
            var sum = 0;
            for (var i = 0; i < digits.Length; i++)
            {
                var d = digits[digits.Length - 1 - i] - '0';
                if (i % 2 == 1) d = d * 2 > 9 ? d * 2 - 9 : d * 2;
                sum += d;
            }
            return sum % 10 == 0;
        });

    /// <summary>
    /// Fails unless the string is an IBAN with a valid ISO 13616 (mod 97) check; Turkish (<c>TR</c>) IBANs must have 26 characters.
    /// Spaces are ignored and lowercase letters are accepted.
    /// </summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, string?> Iban<T>(this IRuleBuilder<T, string?> builder) =>
        Add(builder, "Iban", static (_, v) =>
        {
            if (v is null) return true;
            var iban = v.Replace(" ", "", StringComparison.Ordinal).ToUpperInvariant();
            if (iban.Length is < 15 or > 34 || !char.IsAsciiLetterUpper(iban[0]) || !char.IsAsciiLetterUpper(iban[1])
                || !char.IsAsciiDigit(iban[2]) || !char.IsAsciiDigit(iban[3]) || !iban.All(char.IsAsciiLetterOrDigit))
                return false;
            if (iban.StartsWith("TR", StringComparison.Ordinal) && iban.Length != 26) return false;
            var remainder = 0;
            foreach (var c in iban[4..] + iban[..4])
                remainder = char.IsAsciiDigit(c) ? (remainder * 10 + (c - '0')) % 97 : (remainder * 100 + (c - 'A' + 10)) % 97;
            return remainder == 1;
        });

    /// <summary>Fails unless the string is a Turkish identity number (T.C. kimlik no): 11 digits, not starting with 0, with valid check digits.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, string?> TurkishIdentityNumber<T>(this IRuleBuilder<T, string?> builder) =>
        Add(builder, "TurkishIdentityNumber", static (_, v) => v is null || IsTurkishIdentityNumber(v));

    /// <summary>Fails unless the string is a Turkish tax number (vergi kimlik no, VKN): 10 digits with a valid check digit.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, string?> TurkishTaxNumber<T>(this IRuleBuilder<T, string?> builder) =>
        Add(builder, "TurkishTaxNumber", static (_, v) => v is null || IsTurkishTaxNumber(v));

    /// <summary>
    /// Fails unless the string is a valid Turkish tax number (10 digits, VKN) or identity number (11 digits, T.C. kimlik no) —
    /// the number an invoice needs for a company or a person.
    /// </summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, string?> TurkishTaxOrIdentityNumber<T>(this IRuleBuilder<T, string?> builder) =>
        Add(builder, "TurkishTaxOrIdentityNumber", static (_, v) => v is null || IsTurkishTaxNumber(v) || IsTurkishIdentityNumber(v));

    /// <summary>
    /// Fails unless the string is a Turkish phone number: 10 national digits starting with 2, 3, 4, 5 or 8 (5 only when
    /// <paramref name="mobileOnly"/>), optionally prefixed with <c>0</c>, <c>90</c> or <c>+90</c>. Spaces, dashes and parentheses are ignored.
    /// </summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="mobileOnly">When <see langword="true"/>, only mobile numbers (5xx) pass.</param>
    /// <returns>Options for the check.</returns>
    public static IRuleBuilderOptions<T, string?> TurkishPhoneNumber<T>(this IRuleBuilder<T, string?> builder, bool mobileOnly = false) =>
        Add(builder, "TurkishPhoneNumber", (_, v) =>
        {
            if (v is null) return true;
            var digits = string.Concat(v.Where(c => c is not (' ' or '-' or '(' or ')')));
            if (digits.StartsWith("+90", StringComparison.Ordinal)) digits = digits[3..];
            else if (digits.Length == 12 && digits.StartsWith("90", StringComparison.Ordinal)) digits = digits[2..];
            else if (digits.Length == 11 && digits[0] == '0') digits = digits[1..];
            return digits.Length == 10 && digits.All(char.IsAsciiDigit) && (mobileOnly ? digits[0] == '5' : digits[0] is '2' or '3' or '4' or '5' or '8');
        });

    /// <summary>Sets the severity of the last check's failures (<see cref="Severity.Error"/> by default).</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="severity">The severity.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="NotSupportedException"><paramref name="builder"/> was not created by <c>RuleFor</c> / <c>RuleForEach</c>.</exception>
    public static IRuleBuilderOptions<T, TProperty> WithSeverity<T, TProperty>(this IRuleBuilderOptions<T, TProperty> builder, Severity severity)
    {
        Options(builder).SetSeverity(severity);
        return builder;
    }

    /// <summary>Replaces the property path of every failure of this rule, e.g. to match a DTO or form field name. <c>RuleForEach</c> rules add <c>[index]</c> to it.</summary>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="builder">The rule builder.</param>
    /// <param name="propertyName">The property path to report.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="NotSupportedException"><paramref name="builder"/> was not created by <c>RuleFor</c> / <c>RuleForEach</c>.</exception>
    public static IRuleBuilderOptions<T, TProperty> OverridePropertyName<T, TProperty>(this IRuleBuilderOptions<T, TProperty> builder, string propertyName)
    {
        ArgumentNullException.ThrowIfNull(propertyName);
        Options(builder).SetPropertyName(propertyName);
        return builder;
    }

    private static IRuleOptions Options<T, TProperty>(IRuleBuilderOptions<T, TProperty> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder as IRuleOptions ?? throw new NotSupportedException("This option needs a rule builder created by RuleFor or RuleForEach.");
    }

    private static bool IsTurkishIdentityNumber(string v)
    {
        if (v.Length != 11 || v[0] == '0' || !v.All(char.IsAsciiDigit)) return false;
        int D(int i) => v[i] - '0';
        var odd = D(0) + D(2) + D(4) + D(6) + D(8);
        var even = D(1) + D(3) + D(5) + D(7);
        var tenth = ((odd * 7 - even) % 10 + 10) % 10;
        var eleventh = (odd + even + tenth) % 10;
        return D(9) == tenth && D(10) == eleventh;
    }

    private static bool IsTurkishTaxNumber(string v)
    {
        if (v.Length != 10 || !v.All(char.IsAsciiDigit)) return false;
        var sum = 0;
        for (var i = 0; i < 9; i++)
        {
            var tmp = (v[i] - '0' + 9 - i) % 10;
            var weighted = tmp * (1 << (9 - i)) % 9;
            sum += tmp != 0 && weighted == 0 ? 9 : weighted;
        }
        return (10 - sum % 10) % 10 == v[9] - '0';
    }

    private static bool Fail<T>(ValidationContext<T> context, string name, object? value)
    {
        context.AppendArgument(name, value);
        return false;
    }

    private static bool FailLength<T>(ValidationContext<T> context, string value, int min, int max)
    {
        context.AppendArgument("MinLength", min);
        context.AppendArgument("MaxLength", max);
        context.AppendArgument("TotalLength", value.Length);
        return false;
    }

    private static IRuleBuilderOptions<T, TProperty> Compare<T, TProperty>(IRuleBuilder<T, TProperty> builder, string name, TProperty valueToCompare, Func<int, bool> accept) =>
        Add(builder, name, (ctx, v) => v is null || accept(Comparer<TProperty>.Default.Compare(v, valueToCompare)) || Fail(ctx, "ComparisonValue", valueToCompare));

    private static IRuleBuilderOptions<T, TProperty> Between<T, TProperty>(IRuleBuilder<T, TProperty> builder, string name, TProperty from, TProperty to, Func<int, int, bool> accept)
    {
        if (Comparer<TProperty>.Default.Compare(to, from) < 0) throw new ArgumentOutOfRangeException(nameof(to), "'to' must not be less than 'from'.");
        return Add(builder, name, (ctx, v) =>
        {
            if (v is null || accept(Comparer<TProperty>.Default.Compare(v, from), Comparer<TProperty>.Default.Compare(v, to))) return true;
            ctx.AppendArgument("From", from);
            ctx.AppendArgument("To", to);
            return false;
        });
    }

    private static bool IsEmpty<TProperty>(TProperty value) => value switch
    {
        null => true,
        string s => string.IsNullOrWhiteSpace(s),
        ICollection c => c.Count == 0,
        IEnumerable e => !e.Cast<object>().Any(),
        _ => EqualityComparer<TProperty>.Default.Equals(value, default),
    };

    private static void CheckPrecisionScale(int precision, int scale)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(scale);
        ArgumentOutOfRangeException.ThrowIfLessThan(precision, Math.Max(scale, 1));
    }

    private static bool IsWithinPrecisionScale<T>(ValidationContext<T> context, decimal value, int precision, int scale, bool ignoreTrailingZeros)
    {
        int actualScale = value.Scale;
        if (ignoreTrailingZeros)
        {
            while (actualScale > 0 && value == decimal.Round(value, actualScale - 1)) actualScale--;
        }
        var integerDigits = 0;
        for (var rest = decimal.Truncate(Math.Abs(value)); rest >= 1; rest = decimal.Truncate(rest / 10)) integerDigits++;
        if (actualScale <= scale && integerDigits <= precision - scale) return true;
        context.AppendArgument("ExpectedPrecision", precision);
        context.AppendArgument("ExpectedScale", scale);
        context.AppendArgument("Digits", integerDigits + actualScale);
        context.AppendArgument("ActualScale", actualScale);
        return false;
    }

    private static ulong ToBits(object value) => Type.GetTypeCode(value.GetType()) switch
    {
        TypeCode.Byte or TypeCode.UInt16 or TypeCode.UInt32 or TypeCode.UInt64 => Convert.ToUInt64(value, null),
        _ => unchecked((ulong)Convert.ToInt64(value, null)),
    };
}
