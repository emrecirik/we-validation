using System.Globalization;
using Microsoft.Extensions.DependencyInjection;

namespace We.Validation.Tests;

[CollectionDefinition(nameof(GlobalOptions), DisableParallelization = true)]
public sealed class GlobalOptions;

[Collection(nameof(GlobalOptions))]
public class LocalizationTests
{
    private static readonly InlineValidator<Person> Validator = Inline.For(v =>
    {
        v.RuleFor(x => x.Name).NotEmpty();
        v.RuleFor(x => x.Email).MaximumLength(3);
    });

    [Fact]
    public void Turkish_culture_gives_Turkish_messages()
    {
        Culture.Use("tr-TR");
        var result = Validator.Validate(new Person { Email = "abcdef" });
        Assert.Equal("'Name' boş olmamalıdır.", result.Errors[0].ErrorMessage);
        Assert.Equal("'Email' en fazla 3 karakter olmalıdır. 6 karakter girdiniz.", result.Errors[1].ErrorMessage);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    public void Other_cultures_give_English_messages(string culture)
    {
        Culture.Use(culture);
        Assert.Equal("'Name' must not be empty.", Validator.Validate(new Person()).Single().ErrorMessage);
    }

    [Fact]
    public void Every_rule_key_has_both_languages()
    {
        var manager = new LanguageManager();
        string[] keys = ["NotNull", "Null", "NotEmpty", "Empty", "Equal", "NotEqual", "Length", "MinimumLength", "MaximumLength", "Matches",
            "EmailAddress", "GreaterThan", "GreaterThanOrEqualTo", "LessThan", "LessThanOrEqualTo", "InclusiveBetween", "ExclusiveBetween",
            "PrecisionScale", "IsInEnum", "Must", "MustAsync", "CreditCard", "Iban", "TurkishIdentityNumber", "TurkishTaxNumber", "TurkishTaxOrIdentityNumber", "TurkishPhoneNumber"];
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        var en = CultureInfo.GetCultureInfo("en-US");
        foreach (var key in keys)
        {
            Assert.Contains("{PropertyName}", manager.GetString(key, tr));
            Assert.Contains("{PropertyName}", manager.GetString(key, en));
            Assert.NotEqual(manager.GetString(key, en), manager.GetString(key, tr));
        }
        Assert.Equal(manager.GetString("Must", en), manager.GetString("Unknown", en));
    }

    [Fact]
    public void Placeholders_and_modifiers()
    {
        Culture.Use("en-US");
        var validator = Inline.For(v =>
        {
            v.RuleFor(x => x.Email).MaximumLength(2)
                .WithMessage("{PropertyName}|{PropertyValue}|{MaxLength}|{TotalLength}|{Unknown}|{PropertyPath}")
                .WithErrorCode("TooLong")
                .WithName("E-mail");
            v.RuleFor(x => x.Amount).LessThan(1.5m).WithMessage("{ComparisonValue} {");
        });
        var result = validator.Validate(new Person { Email = "abc", Amount = 2 });
        Assert.Equal("E-mail|abc|2|3|{Unknown}|Email", result.Errors[0].ErrorMessage);
        Assert.Equal("TooLong", result.Errors[0].ErrorCode);
        Assert.Equal("1.5 {", result.Errors[1].ErrorMessage);

        Culture.Use("tr-TR");
        Assert.Equal("1,5 {", validator.Validate(new Person { Amount = 2 }).Single().ErrorMessage);
    }

    [Fact]
    public void Default_display_name_splits_PascalCase()
    {
        Assert.Equal("Customer Email", ValidatorConfiguration.DefaultDisplayName(typeof(Person), new FakeMember("CustomerEmail"), null));
        Assert.Equal("VAT Number", ValidatorConfiguration.DefaultDisplayName(typeof(Person), new FakeMember("VATNumber"), null));
        Assert.Null(ValidatorConfiguration.DefaultDisplayName(typeof(Person), null, null));
    }

    [Fact]
    public void Global_language_manager_and_display_name_resolver_can_be_replaced()
    {
        Culture.Use("en-US");
        var options = ValidatorOptions.Global;
        var originalManager = options.LanguageManager;
        var originalResolver = options.DisplayNameResolver;
        try
        {
            options.LanguageManager = new UpperManager();
            options.DisplayNameResolver = (_, member, _) => member?.Name == "Name" ? "Ad" : null;
            Assert.Equal("NOTEMPTY:Ad", Validator.Validate(new Person()).Single().ErrorMessage);
            options.DisplayNameResolver = null;
            Assert.Equal("NOTEMPTY:Name", Validator.Validate(new Person()).Single().ErrorMessage);
        }
        finally
        {
            options.LanguageManager = originalManager;
            options.DisplayNameResolver = originalResolver;
        }
    }

    private sealed class UpperManager : ILanguageManager
    {
        public string GetString(string ruleKey, CultureInfo? culture = null) => ruleKey.ToUpperInvariant() + ":{PropertyName}";
    }

    private sealed class FakeMember(string name) : System.Reflection.MemberInfo
    {
        public override string Name => name;
        public override System.Reflection.MemberTypes MemberType => System.Reflection.MemberTypes.Property;
        public override Type? DeclaringType => null;
        public override Type? ReflectedType => null;
        public override object[] GetCustomAttributes(bool inherit) => [];
        public override object[] GetCustomAttributes(Type attributeType, bool inherit) => [];
        public override bool IsDefined(Type attributeType, bool inherit) => false;
    }
}

public class DependencyInjectionTests
{
    public sealed class PersonValidator : Validator<Person>
    {
        public PersonValidator() => RuleFor(x => x.Name).NotEmpty();
    }

    public abstract class AbstractPersonValidator : Validator<Person>;

    public sealed class DerivedAddressValidator : BaseAddressValidator;

    public class BaseAddressValidator : Validator<Address>;

    [Fact]
    public void Registers_concrete_validators_as_scoped_by_default()
    {
        var services = new ServiceCollection().AddWeValidation(typeof(PersonValidator).Assembly);
        var descriptor = Assert.Single(services, d => d.ServiceType == typeof(IValidator<Person>) && d.ImplementationType == typeof(PersonValidator));
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
        Assert.DoesNotContain(services, d => d.ImplementationType == typeof(AbstractPersonValidator));
        Assert.Contains(services, d => d.ServiceType == typeof(IValidator<Address>) && d.ImplementationType == typeof(DerivedAddressValidator));

        // Other test validators need constructor arguments, so resolve only this registration.
        IServiceCollection single = new ServiceCollection();
        single.Add(descriptor);
        using var provider = single.BuildServiceProvider();
        using var scope = provider.CreateScope();
        Assert.Contains(scope.ServiceProvider.GetServices<IValidator<Person>>(), v => v is PersonValidator);
    }

    [Fact]
    public void Lifetime_option_and_idempotent_registration()
    {
        var services = new ServiceCollection()
            .AddValidatorsFromAssemblyContaining<PersonValidator>(ServiceLifetime.Singleton)
            .AddValidatorsFromAssemblyContaining<PersonValidator>();
        var descriptor = Assert.Single(services, d => d.ImplementationType == typeof(PersonValidator));
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact]
    public void Requires_an_assembly() =>
        Assert.Throws<ArgumentException>(() => new ServiceCollection().AddWeValidation());
}
