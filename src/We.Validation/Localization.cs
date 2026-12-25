using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;

namespace We.Validation;

/// <summary>Global settings for every validator.</summary>
public static class ValidatorOptions
{
    /// <summary>The global configuration.</summary>
    public static ValidatorConfiguration Global { get; } = new();
}

/// <summary>Settings shared by every validator. Set them once at application start.</summary>
public sealed class ValidatorConfiguration
{
    internal ValidatorConfiguration()
    {
    }

    /// <summary>Supplies the default error messages. English and Turkish by default, picked from <see cref="CultureInfo.CurrentUICulture"/>.</summary>
    public ILanguageManager LanguageManager { get; set; } = new LanguageManager();

    /// <summary>
    /// Resolves the <c>{PropertyName}</c> display name of a rule without <c>WithName</c>, from the validated type, the member and the
    /// rule expression. Returning <see langword="null"/> falls back to the property path. By default splits PascalCase
    /// (<c>CustomerCode</c> becomes <c>Customer Code</c>).
    /// </summary>
    public Func<Type, MemberInfo?, LambdaExpression?, string?>? DisplayNameResolver { get; set; } = DefaultDisplayName;

    /// <summary>The default <see cref="DisplayNameResolver"/>: the member name with PascalCase split into words.</summary>
    /// <param name="type">The validated type.</param>
    /// <param name="member">The member the rule is for; <see langword="null"/> for non-member expressions.</param>
    /// <param name="expression">The rule expression.</param>
    /// <returns>The display name, or <see langword="null"/> when there is no member.</returns>
    public static string? DefaultDisplayName(Type type, MemberInfo? member, LambdaExpression? expression)
    {
        if (member is null) return null;
        var name = member.Name;
        var sb = new StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]) && (char.IsLower(name[i - 1]) || (i + 1 < name.Length && char.IsLower(name[i + 1]) && char.IsUpper(name[i - 1]))))
                sb.Append(' ');
            sb.Append(name[i]);
        }
        return sb.ToString();
    }
}

/// <summary>The built-in English and Turkish messages. Turkish is used when the culture's language is <c>tr</c>, English otherwise.</summary>
public sealed class LanguageManager : ILanguageManager
{
    private const string Fallback = "Must";

    private static readonly Dictionary<string, string> English = new(StringComparer.Ordinal)
    {
        ["NotNull"] = "'{PropertyName}' must not be empty.",
        ["Null"] = "'{PropertyName}' must be empty.",
        ["NotEmpty"] = "'{PropertyName}' must not be empty.",
        ["Empty"] = "'{PropertyName}' must be empty.",
        ["Equal"] = "'{PropertyName}' must be equal to '{ComparisonValue}'.",
        ["NotEqual"] = "'{PropertyName}' must not be equal to '{ComparisonValue}'.",
        ["Length"] = "'{PropertyName}' must be between {MinLength} and {MaxLength} characters. You entered {TotalLength} characters.",
        ["MinimumLength"] = "The length of '{PropertyName}' must be at least {MinLength} characters. You entered {TotalLength} characters.",
        ["MaximumLength"] = "The length of '{PropertyName}' must be {MaxLength} characters or fewer. You entered {TotalLength} characters.",
        ["Matches"] = "'{PropertyName}' is not in the correct format.",
        ["EmailAddress"] = "'{PropertyName}' is not a valid email address.",
        ["GreaterThan"] = "'{PropertyName}' must be greater than '{ComparisonValue}'.",
        ["GreaterThanOrEqualTo"] = "'{PropertyName}' must be greater than or equal to '{ComparisonValue}'.",
        ["LessThan"] = "'{PropertyName}' must be less than '{ComparisonValue}'.",
        ["LessThanOrEqualTo"] = "'{PropertyName}' must be less than or equal to '{ComparisonValue}'.",
        ["InclusiveBetween"] = "'{PropertyName}' must be between {From} and {To}. You entered {PropertyValue}.",
        ["ExclusiveBetween"] = "'{PropertyName}' must be between {From} and {To} (exclusive). You entered {PropertyValue}.",
        ["PrecisionScale"] = "'{PropertyName}' must not be more than {ExpectedPrecision} digits in total, with allowance for {ExpectedScale} decimals. {Digits} digits and {ActualScale} decimals were found.",
        ["IsInEnum"] = "'{PropertyName}' has a range of values which does not include '{PropertyValue}'.",
        ["Must"] = "The specified condition was not met for '{PropertyName}'.",
        ["MustAsync"] = "The specified condition was not met for '{PropertyName}'.",
        ["CreditCard"] = "'{PropertyName}' is not a valid credit card number.",
        ["Iban"] = "'{PropertyName}' is not a valid IBAN.",
        ["TurkishIdentityNumber"] = "'{PropertyName}' is not a valid Turkish identity number.",
        ["TurkishTaxNumber"] = "'{PropertyName}' is not a valid Turkish tax number.",
        ["TurkishTaxOrIdentityNumber"] = "'{PropertyName}' is not a valid Turkish tax number or identity number.",
        ["TurkishPhoneNumber"] = "'{PropertyName}' is not a valid Turkish phone number.",
    };

    private static readonly Dictionary<string, string> Turkish = new(StringComparer.Ordinal)
    {
        ["NotNull"] = "'{PropertyName}' boş olmamalıdır.",
        ["Null"] = "'{PropertyName}' boş olmalıdır.",
        ["NotEmpty"] = "'{PropertyName}' boş olmamalıdır.",
        ["Empty"] = "'{PropertyName}' boş olmalıdır.",
        ["Equal"] = "'{PropertyName}', '{ComparisonValue}' değerine eşit olmalıdır.",
        ["NotEqual"] = "'{PropertyName}', '{ComparisonValue}' değerine eşit olmamalıdır.",
        ["Length"] = "'{PropertyName}' {MinLength} ile {MaxLength} karakter arasında olmalıdır. {TotalLength} karakter girdiniz.",
        ["MinimumLength"] = "'{PropertyName}' en az {MinLength} karakter olmalıdır. {TotalLength} karakter girdiniz.",
        ["MaximumLength"] = "'{PropertyName}' en fazla {MaxLength} karakter olmalıdır. {TotalLength} karakter girdiniz.",
        ["Matches"] = "'{PropertyName}' doğru biçimde değil.",
        ["EmailAddress"] = "'{PropertyName}' geçerli bir e-posta adresi değil.",
        ["GreaterThan"] = "'{PropertyName}', '{ComparisonValue}' değerinden büyük olmalıdır.",
        ["GreaterThanOrEqualTo"] = "'{PropertyName}' en az '{ComparisonValue}' olmalıdır.",
        ["LessThan"] = "'{PropertyName}', '{ComparisonValue}' değerinden küçük olmalıdır.",
        ["LessThanOrEqualTo"] = "'{PropertyName}' en fazla '{ComparisonValue}' olmalıdır.",
        ["InclusiveBetween"] = "'{PropertyName}' {From} ile {To} arasında olmalıdır. Girilen değer: {PropertyValue}.",
        ["ExclusiveBetween"] = "'{PropertyName}' {From} ile {To} arasında olmalıdır (sınırlar hariç). Girilen değer: {PropertyValue}.",
        ["PrecisionScale"] = "'{PropertyName}' toplam en fazla {ExpectedPrecision} basamak, bunların en fazla {ExpectedScale} tanesi ondalık olmalıdır. {Digits} basamak ve {ActualScale} ondalık basamak girdiniz.",
        ["IsInEnum"] = "'{PropertyName}' için '{PropertyValue}' geçerli bir değer değil.",
        ["Must"] = "'{PropertyName}' için belirtilen koşul sağlanmadı.",
        ["MustAsync"] = "'{PropertyName}' için belirtilen koşul sağlanmadı.",
        ["CreditCard"] = "'{PropertyName}' geçerli bir kredi kartı numarası değil.",
        ["Iban"] = "'{PropertyName}' geçerli bir IBAN değil.",
        ["TurkishIdentityNumber"] = "'{PropertyName}' geçerli bir T.C. kimlik numarası değil.",
        ["TurkishTaxNumber"] = "'{PropertyName}' geçerli bir vergi kimlik numarası değil.",
        ["TurkishTaxOrIdentityNumber"] = "'{PropertyName}' geçerli bir vergi kimlik numarası ya da T.C. kimlik numarası değil.",
        ["TurkishPhoneNumber"] = "'{PropertyName}' geçerli bir telefon numarası değil.",
    };

    /// <inheritdoc />
    public string GetString(string ruleKey, CultureInfo? culture = null)
    {
        var messages = (culture ?? CultureInfo.CurrentUICulture).TwoLetterISOLanguageName == "tr" ? Turkish : English;
        return messages.TryGetValue(ruleKey, out var message) ? message : messages[Fallback];
    }
}
