# We.Validation

[![NuGet version](https://img.shields.io/nuget/v/WeValidation.svg)](https://www.nuget.org/packages/WeValidation)
[![NuGet downloads](https://img.shields.io/nuget/dt/WeValidation.svg)](https://www.nuget.org/packages/WeValidation)
[![CI](https://github.com/emrecirik/we-validation/actions/workflows/ci.yml/badge.svg)](https://github.com/emrecirik/we-validation/actions/workflows/ci.yml)
[![MIT License](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![.NET 8 | 10](https://img.shields.io/badge/.NET-8%20%C2%B7%2010-512bd4.svg)](https://dotnet.microsoft.com)
[![Languages](https://img.shields.io/badge/messages-EN%20%C2%B7%20TR-5b5bd6.svg)](#localization)

[Türkçe](README.tr.md)

Free, open-source, strongly-typed validation for .NET — MIT.

Rules are declared with lambdas, checked by the compiler and reported with property paths your UI
can bind to (`Customer.Code`, `Lines[2].Quantity`). If you know FluentValidation, you already know
the API; [the differences](#migrating-from-fluentvalidation) fit in one table.

## Features

- `RuleFor(x => x.Customer.Code)` / `RuleForEach(x => x.Lines)` with dotted and indexed paths
- 25+ built-in rules, including `PrecisionScale` for `decimal(18,2)` columns and `IsInEnum` for `[Flags]`
- **Turkish identifiers built in:** `TurkishIdentityNumber()` (T.C. kimlik no), `TurkishTaxNumber()` (VKN),
  `TurkishTaxOrIdentityNumber()` (either, as on an invoice) and `Iban()` check the official check digits, not just the
  length; `TurkishPhoneNumber()` accepts `0532…`, `+90 532…` and landlines
- Rule sets: `RuleSet("Create", …)` and `Validate(x, o => o.IncludeRuleSets("Create"))`
- `Custom(...)` reports several failures from one rule; `WithSeverity(...)` marks warnings and info
- Nested validators (`SetValidator`) and inline ones (`ChildRules`); a `null` child or collection is
  skipped, never a `NullReferenceException`
- `When` / `Unless` per rule and around a block of rules, `Include`, cascade modes
- Asynchronous rules (`MustAsync`) with cancellation; `Validate` refuses to run them synchronously
- **English and Turkish messages** out of the box, chosen by `CultureInfo.CurrentUICulture`, replaceable globally
- `OmitAttemptedValue()` keeps passwords and tokens out of the failures
- `services.AddWeValidation(...)` registers every validator for dependency injection
- Expressions are compiled once per rule — no reflection while validating
- .NET 8 and .NET 10; one dependency (`Microsoft.Extensions.DependencyInjection.Abstractions`)

## Install

```bash
dotnet add package WeValidation
```

## Quick start

The whole of [`samples/We.Validation.Sample/Program.cs`](samples/We.Validation.Sample/Program.cs):

```csharp
using System.Globalization;
using We.Validation;

var order = new Order
{
    Number = "",
    CustomerEmail = "not-an-email",
    Customer = new Customer { Code = "C-000000000000001", Name = "Acme Ltd.", TaxNumber = "12345" },
    Lines =
    [
        new OrderLine { ProductCode = "P-1", Quantity = 2, UnitPrice = 10.50m },
        new OrderLine { ProductCode = "", Quantity = 0, UnitPrice = 1.999m },
    ],
};

var validator = new OrderValidator();

foreach (var culture in new[] { "tr-TR", "en-US" })
{
    CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = new CultureInfo(culture);
    var result = validator.Validate(order);
    Console.WriteLine($"[{culture}] valid: {result.IsValid}");
    foreach (var error in result.Errors)
        Console.WriteLine($"  {error.PropertyName} ({error.ErrorCode}): {error.ErrorMessage}");
}

public sealed class Order
{
    public string Number { get; set; } = "";
    public string? CustomerEmail { get; set; }
    public Customer? Customer { get; set; }
    public List<OrderLine> Lines { get; set; } = [];
}

public sealed class Customer
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? TaxNumber { get; set; }
}

public sealed class OrderLine
{
    public string ProductCode { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public sealed class OrderValidator : Validator<Order>
{
    public OrderValidator()
    {
        RuleFor(x => x.Number).NotEmpty().MaximumLength(16);
        RuleFor(x => x.CustomerEmail).EmailAddress().When(x => x.CustomerEmail is not null);
        RuleFor(x => x.Customer).NotNull().SetValidator(new CustomerValidator());
        RuleFor(x => x.Lines).NotEmpty();
        RuleForEach(x => x.Lines).SetValidator(new OrderLineValidator());
    }
}

public sealed class CustomerValidator : Validator<Customer>
{
    public CustomerValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(15);
        RuleFor(x => x.Name).NotEmpty();
        RuleFor(x => x.TaxNumber).TaxNumber();
    }
}

public sealed class OrderLineValidator : Validator<OrderLine>
{
    public OrderLineValidator()
    {
        RuleFor(x => x.ProductCode).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.UnitPrice).PrecisionScale(18, 2, ignoreTrailingZeros: true);
    }
}

public static class CustomRules
{
    // A reusable rule is an extension method on IRuleBuilder<T, TProperty>.
    public static IRuleBuilderOptions<T, string?> TaxNumber<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(v => v is null || (v.Length == 10 && v.All(char.IsAsciiDigit)))
            .WithMessage("'{PropertyName}' must be a 10-digit tax number.")
            .WithErrorCode("TaxNumber");
}
```

Output (first lines of each language):

```text
[tr-TR] valid: False
  Number (NotEmpty): 'Number' boş olmamalıdır.
  Customer.Code (MaximumLength): 'Code' en fazla 15 karakter olmalıdır. 17 karakter girdiniz.
  Lines[1].Quantity (GreaterThan): 'Quantity', '0' değerinden büyük olmalıdır.
[en-US] valid: False
  Number (NotEmpty): 'Number' must not be empty.
  Customer.Code (MaximumLength): The length of 'Code' must be 15 characters or fewer. You entered 17 characters.
  Lines[1].Quantity (GreaterThan): 'Quantity' must be greater than '0'.
```

Use `await validator.ValidateAsync(order, ct)` when a validator has asynchronous rules, and
`await validator.ValidateAndThrowAsync(order, ct)` to get a `ValidationException` instead of a result.
`result.ToDictionary()` gives the `IDictionary<string, string[]>` that ASP.NET Core's
`ValidationProblemDetails` expects.

## Built-in rules

The error code of every rule is its name. A `null` value passes most rules — pair them with
`NotNull()` / `NotEmpty()` when the value is required.

| Rule | Fails when | Placeholders | `null` |
|------|-----------|--------------|--------|
| `NotNull()` | value is `null` | | fails |
| `Null()` | value is not `null` | | passes |
| `NotEmpty()` | `null`, blank string, empty collection, `default` (0, `Guid.Empty`) | | fails |
| `Empty()` | value is not empty | | passes |
| `Equal(value)` / `NotEqual(value)` | value is (not) equal | `{ComparisonValue}` | compared |
| `Length(min, max)` | string length outside the range | `{MinLength}` `{MaxLength}` `{TotalLength}` | passes |
| `MinimumLength(n)` / `MaximumLength(n)` | string too short / too long | `{MinLength}` / `{MaxLength}`, `{TotalLength}` | passes |
| `Matches(regex)` / `Matches(pattern)` | string does not match | `{RegularExpression}` | passes |
| `EmailAddress()` | not exactly one `@` with text on both sides | | passes |
| `GreaterThan` / `GreaterThanOrEqualTo` / `LessThan` / `LessThanOrEqualTo` | comparison fails | `{ComparisonValue}` | passes |
| `InclusiveBetween(from, to)` / `ExclusiveBetween(from, to)` | outside the range | `{From}` `{To}` | passes |
| `PrecisionScale(precision, scale, ignoreTrailingZeros)` | more digits or decimals than `decimal(precision, scale)` holds | `{ExpectedPrecision}` `{ExpectedScale}` `{Digits}` `{ActualScale}` | passes |
| `IsInEnum()` | not a defined member (or combination of members, for `[Flags]`) | | passes |
| `CreditCard()` | not 13–19 digits passing the Luhn check (spaces and dashes ignored) | | passes |
| `Iban()` | ISO 13616 mod-97 check fails; `TR` IBANs must have 26 characters (spaces ignored) | | passes |
| `TurkishIdentityNumber()` | not 11 digits starting with 1–9 with valid T.C. kimlik no check digits | | passes |
| `TurkishTaxNumber()` | not 10 digits with a valid VKN check digit | | passes |
| `TurkishTaxOrIdentityNumber()` | neither a valid VKN nor a valid T.C. kimlik no | | passes |
| `TurkishPhoneNumber(mobileOnly = false)` | not 10 national digits starting with 2–5 or 8 (5 with `mobileOnly`), after an optional `0`, `90` or `+90`; spaces, dashes and parentheses ignored | | passes |
| `Must(v => …)` / `Must((x, v) => …)` | the predicate returns `false` | | your call |
| `MustAsync((v, ct) => …)` / `MustAsync((x, v, ct) => …)` | the async predicate returns `false` | | your call |
| `SetValidator(validator)` / `ChildRules(v => …)` | the nested validator fails (paths are prefixed) | | skipped |
| `Custom((v, context) => …)` | the action calls `context.AddFailure(…)` (any number of times) | | your call |

Every message also gets `{PropertyName}` (the display name), `{PropertyValue}` and `{PropertyPath}`.

Modifiers: `WithMessage("…")`, `WithErrorCode("…")`, `WithName("…")`, `When(x => …)` /
`Unless(x => …)` (they apply to every check before them in the rule), `Cascade(CascadeMode.Stop)`
right after `RuleFor`, `OmitAttemptedValue()`, `WithSeverity(Severity.Warning)` (for the last check;
`ValidationFailure.Severity` is `Error` by default and every failure still makes the result invalid) and
`OverridePropertyName("…")` (the path reported for the whole rule, e.g. a form field name).

## Rule sets

Rules declared inside `RuleSet` run only when their rule set is selected; a plain `Validate` runs only the
rules outside every rule set. Several names can be given as `"Create,Update"`.

```csharp
public sealed class CustomerValidator : Validator<Customer>
{
    public CustomerValidator()
    {
        RuleFor(x => x.Name).NotEmpty();
        RuleSet("Create", () => RuleFor(x => x.TaxNumber).NotEmpty().TurkishTaxOrIdentityNumber());
    }
}

validator.Validate(customer);                                                       // Name only
validator.Validate(customer, o => o.IncludeRuleSets("Create"));                     // TaxNumber only
validator.Validate(customer, o => o.IncludeRuleSets("Create").IncludeRulesNotInRuleSet()); // both
await validator.ValidateAsync(customer, o => o.IncludeAllRuleSets(), ct);           // everything
```

Rule set names are case-insensitive, and `"default"` stands for the rules outside any rule set. `Include`d
validators use the same selection; nested validators (`SetValidator`, `ChildRules`) run their default rules.

## Custom rules

A reusable rule is an extension method on `IRuleBuilder<T, TProperty>` (from the sample):

```csharp
public static class CustomRules
{
    // A reusable rule is an extension method on IRuleBuilder<T, TProperty>.
    public static IRuleBuilderOptions<T, string?> TaxNumber<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(v => v is null || (v.Length == 10 && v.All(char.IsAsciiDigit)))
            .WithMessage("'{PropertyName}' must be a 10-digit tax number.")
            .WithErrorCode("TaxNumber");
}
```

For a rule with its own message key and placeholders, implement `IPropertyValidator<T, TProperty>`
(or `IAsyncPropertyValidator<T, TProperty>`) and add it with `rule.SetValidator(new MyRule())`; its
`Name` is the error code and the message key, and `context.AppendArgument("Name", value)` fills a
`{Name}` placeholder.

For checks that report more than one failure, use `Custom`; `AddFailure("Quantity", "…")` reports a
member of the current property (`Lines[2].Quantity`):

```csharp
RuleForEach(x => x.Lines).Custom((line, context) =>
{
    if (line.Quantity <= 0) context.AddFailure("Quantity", "Quantity must be positive.");
    if (line.UnitPrice < 0) context.AddFailure("UnitPrice", "Unit price must not be negative.");
});
```

## Localization

Default messages come in English and Turkish: a `CultureInfo.CurrentUICulture` whose language is
`tr` gets Turkish, every other culture English. Numbers in messages are formatted with
`CultureInfo.CurrentCulture` (`1,5` in Turkish).

Replace the messages, or add a language, with your own `ILanguageManager`, and the property display
names with `DisplayNameResolver` (by default `CustomerCode` is shown as `Customer Code`):

```csharp
ValidatorOptions.Global.LanguageManager = new MyLanguageManager(); // string GetString(string ruleKey, CultureInfo? culture = null)
ValidatorOptions.Global.DisplayNameResolver = (type, member, expression) => member?.Name switch
{
    "CustomerCode" => "Müşteri kodu",
    _ => ValidatorConfiguration.DefaultDisplayName(type, member, expression),
};
```

## Dependency injection

```csharp
services.AddWeValidation(typeof(OrderValidator).Assembly);           // scoped IValidator<T>
services.AddValidatorsFromAssemblyContaining<OrderValidator>(ServiceLifetime.Singleton);
```

Every non-abstract `Validator<T>` in the scanned assemblies is registered as `IValidator<T>`;
scanning the same assembly twice adds nothing.

## Migrating from FluentValidation

Most validators move over by changing the base class and the `using`.

| | FluentValidation | We.Validation |
|---|---|---|
| Base class | `AbstractValidator<T>` | `Validator<T>` |
| Namespace | `FluentValidation` | `We.Validation` |
| DI registration | `AddValidatorsFromAssembly(asm)` | `AddWeValidation(asm)` — registers `IValidator<T>` only, not the concrete type |
| `Validate` with async rules | throws `AsyncValidatorInvokedSynchronouslyException` | throws `InvalidOperationException` |
| Default messages | many languages | English and Turkish; others through `ILanguageManager` |
| `ILanguageManager` | class with per-culture tables | one method: `GetString(ruleKey, culture)` |
| `ValidationFailure` | mutable class with `Severity`, `CustomState` … | immutable record: `PropertyName`, `ErrorMessage`, `ErrorCode`, `AttemptedValue`, `Severity` |
| Hiding secrets | — | `OmitAttemptedValue()` |
| Comparing with another property (`Equal(x => x.Other)`) | built in | `Must((x, v) => v == x.Other)` |
| `WithSeverity`, `OverridePropertyName`, `Custom` | built in | same |
| `WithMessage(x => …)`, `WithState` | built in | not available |
| T.C. kimlik no, VKN, IBAN, phone | — | `TurkishIdentityNumber()`, `TurkishTaxNumber()`, `TurkishTaxOrIdentityNumber()`, `Iban()`, `TurkishPhoneNumber()` |
| Rule sets | `Validate(x, o => o.IncludeRuleSets("A"))` | same; nested validators run their default rules |
| `DependentRules`, `Transform`, `ClassLevelCascadeMode` | built in | not available — use `When`, `Include` and `Cascade` |
| Rule-level `When` / `Unless` | apply to all preceding checks | same |

## Contributing

Issues and pull requests are welcome — see [CONTRIBUTING.md](CONTRIBUTING.md).

## License

[MIT](LICENSE) © 2026 Emre CIRIK
