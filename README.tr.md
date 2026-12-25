# We.Validation

[![NuGet version](https://img.shields.io/nuget/v/WeValidation.svg)](https://www.nuget.org/packages/WeValidation)
[![NuGet downloads](https://img.shields.io/nuget/dt/WeValidation.svg)](https://www.nuget.org/packages/WeValidation)
[![CI](https://github.com/emrecirik/we-validation/actions/workflows/ci.yml/badge.svg)](https://github.com/emrecirik/we-validation/actions/workflows/ci.yml)
[![MIT License](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![.NET 8 | 10](https://img.shields.io/badge/.NET-8%20%C2%B7%2010-512bd4.svg)](https://dotnet.microsoft.com)
[![Languages](https://img.shields.io/badge/messages-EN%20%C2%B7%20TR-5b5bd6.svg)](#yerelleştirme)

[English](README.md)

.NET için ücretsiz, açık kaynak, tip güvenli doğrulama — MIT.

Kurallar lambda ile yazılır, derleyici tarafından denetlenir ve arayüzünüzün doğrudan bağlanabileceği
özellik yollarıyla raporlanır (`Customer.Code`, `Lines[2].Quantity`). FluentValidation biliyorsanız
API'yi de biliyorsunuz; [farklar](#fluentvalidationdan-geçiş) tek bir tabloya sığıyor.

## Özellikler

- `RuleFor(x => x.Customer.Code)` / `RuleForEach(x => x.Lines)`, noktalı ve indeksli yollarla
- 25'ten fazla hazır kural; `decimal(18,2)` kolonları için `PrecisionScale`, `[Flags]` destekli `IsInEnum`
- **Türkiye'ye özel kurallar hazır:** `TurkishIdentityNumber()` (T.C. kimlik no), `TurkishTaxNumber()` (VKN),
  `TurkishTaxOrIdentityNumber()` (faturadaki gibi ikisinden biri) ve `Iban()` yalnız uzunluğa değil resmi kontrol
  hanelerine bakar; `TurkishPhoneNumber()` `0532…`, `+90 532…` ve sabit hatları kabul eder
- Kural setleri: `RuleSet("Create", …)` ve `Validate(x, o => o.IncludeRuleSets("Create"))`
- `Custom(...)` tek kuraldan birden çok hata bildirir; `WithSeverity(...)` uyarı ve bilgi seviyesi verir
- İç içe doğrulayıcılar (`SetValidator`) ve satır içi kurallar (`ChildRules`); `null` alt nesne ya da
  koleksiyon atlanır, asla `NullReferenceException` olmaz
- Kural başına ve kural bloğu için `When` / `Unless`, `Include`, cascade modları
- İptal edilebilir asenkron kurallar (`MustAsync`); `Validate` bunları senkron çalıştırmayı reddeder
- Kutudan çıktığı gibi **Türkçe ve İngilizce mesajlar**; `CultureInfo.CurrentUICulture`'a göre seçilir, global olarak değiştirilebilir
- `OmitAttemptedValue()` parola ve token'ları hata kayıtlarının dışında tutar
- `services.AddWeValidation(...)` tüm doğrulayıcıları DI'a kaydeder
- İfadeler kural başına bir kez derlenir — doğrulama sırasında reflection yok
- .NET 8 ve .NET 10; tek bağımlılık (`Microsoft.Extensions.DependencyInjection.Abstractions`)

## Kurulum

```bash
dotnet add package WeValidation
```

## Hızlı başlangıç

[`samples/We.Validation.Sample/Program.cs`](samples/We.Validation.Sample/Program.cs) dosyasının tamamı:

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

Çıktı (her dilin ilk satırları):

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

Doğrulayıcıda asenkron kural varsa `await validator.ValidateAsync(order, ct)` kullanın; sonuç yerine
`ValidationException` almak için `await validator.ValidateAndThrowAsync(order, ct)`.
`result.ToDictionary()`, ASP.NET Core'un `ValidationProblemDetails`'inin beklediği
`IDictionary<string, string[]>` yapısını verir.

## Hazır kurallar

Her kuralın hata kodu kendi adıdır. Kuralların çoğu `null` değeri geçerli sayar — değer zorunluysa
`NotNull()` / `NotEmpty()` ile birlikte kullanın.

| Kural | Ne zaman hata verir | Yer tutucular | `null` |
|-------|---------------------|---------------|--------|
| `NotNull()` | değer `null` | | hata |
| `Null()` | değer `null` değil | | geçer |
| `NotEmpty()` | `null`, boş/boşluk metin, boş koleksiyon, `default` (0, `Guid.Empty`) | | hata |
| `Empty()` | değer boş değil | | geçer |
| `Equal(değer)` / `NotEqual(değer)` | değer eşit (değil) | `{ComparisonValue}` | karşılaştırılır |
| `Length(min, max)` | metin uzunluğu aralık dışında | `{MinLength}` `{MaxLength}` `{TotalLength}` | geçer |
| `MinimumLength(n)` / `MaximumLength(n)` | metin çok kısa / çok uzun | `{MinLength}` / `{MaxLength}`, `{TotalLength}` | geçer |
| `Matches(regex)` / `Matches(desen)` | metin desene uymuyor | `{RegularExpression}` | geçer |
| `EmailAddress()` | iki yanında metin olan tek bir `@` yok | | geçer |
| `GreaterThan` / `GreaterThanOrEqualTo` / `LessThan` / `LessThanOrEqualTo` | karşılaştırma sağlanmıyor | `{ComparisonValue}` | geçer |
| `InclusiveBetween(from, to)` / `ExclusiveBetween(from, to)` | aralık dışında | `{From}` `{To}` | geçer |
| `PrecisionScale(precision, scale, ignoreTrailingZeros)` | `decimal(precision, scale)` kolonuna sığmayacak kadar basamak/ondalık | `{ExpectedPrecision}` `{ExpectedScale}` `{Digits}` `{ActualScale}` | geçer |
| `IsInEnum()` | tanımlı bir üye değil (`[Flags]` için: üyelerin birleşimi değil) | | geçer |
| `CreditCard()` | Luhn kontrolünü geçen 13–19 hane değil (boşluk ve tire yok sayılır) | | geçer |
| `Iban()` | ISO 13616 mod-97 kontrolü tutmuyor; `TR` IBAN'ları 26 karakter olmalı (boşluklar yok sayılır) | | geçer |
| `TurkishIdentityNumber()` | 1–9 ile başlayan, kontrol haneleri doğru 11 haneli T.C. kimlik no değil | | geçer |
| `TurkishTaxNumber()` | kontrol hanesi doğru 10 haneli VKN değil | | geçer |
| `TurkishTaxOrIdentityNumber()` | ne geçerli bir VKN ne geçerli bir T.C. kimlik no | | geçer |
| `TurkishPhoneNumber(mobileOnly = false)` | isteğe bağlı `0`, `90` ya da `+90` önekinden sonra 2–5 veya 8 ile başlayan 10 hane değil (`mobileOnly` ile yalnız 5); boşluk, tire ve parantez yok sayılır | | geçer |
| `Must(v => …)` / `Must((x, v) => …)` | koşul `false` döner | | size kalmış |
| `MustAsync((v, ct) => …)` / `MustAsync((x, v, ct) => …)` | asenkron koşul `false` döner | | size kalmış |
| `SetValidator(validator)` / `ChildRules(v => …)` | iç doğrulayıcı hata verir (yollar önek alır) | | atlanır |
| `Custom((v, context) => …)` | eylem `context.AddFailure(…)` çağırır (istediği kadar) | | size kalmış |

Her mesajda ayrıca `{PropertyName}` (görünen ad), `{PropertyValue}` ve `{PropertyPath}` kullanılabilir.

Değiştiriciler: `WithMessage("…")`, `WithErrorCode("…")`, `WithName("…")`, `When(x => …)` /
`Unless(x => …)` (kuralda kendilerinden önceki tüm kontrollere uygulanır), `RuleFor`'dan hemen sonra
`Cascade(CascadeMode.Stop)`, `OmitAttemptedValue()`, `WithSeverity(Severity.Warning)` (son kontrol için;
`ValidationFailure.Severity` varsayılan olarak `Error`'dır ve her hata sonucu yine geçersiz yapar) ve
`OverridePropertyName("…")` (kuralın tamamı için bildirilen yol, örn. form alanı adı).

## Kural setleri

`RuleSet` içinde tanımlanan kurallar yalnız o set seçildiğinde çalışır; düz `Validate` yalnız hiçbir sete ait
olmayan kuralları çalıştırır. Birden çok ad `"Create,Update"` biçiminde verilebilir.

```csharp
public sealed class CustomerValidator : Validator<Customer>
{
    public CustomerValidator()
    {
        RuleFor(x => x.Name).NotEmpty();
        RuleSet("Create", () => RuleFor(x => x.TaxNumber).NotEmpty().TurkishTaxOrIdentityNumber());
    }
}

validator.Validate(customer);                                                       // yalnız Name
validator.Validate(customer, o => o.IncludeRuleSets("Create"));                     // yalnız TaxNumber
validator.Validate(customer, o => o.IncludeRuleSets("Create").IncludeRulesNotInRuleSet()); // ikisi de
await validator.ValidateAsync(customer, o => o.IncludeAllRuleSets(), ct);           // hepsi
```

Set adlarında büyük/küçük harf fark etmez; `"default"` hiçbir sete ait olmayan kuralları temsil eder. `Include`
edilen doğrulayıcılar aynı seçimi kullanır; iç doğrulayıcılar (`SetValidator`, `ChildRules`) kendi varsayılan
kurallarını çalıştırır.

## Özel kurallar

Tekrar kullanılabilir bir kural, `IRuleBuilder<T, TProperty>` üzerinde bir extension metottur (örnekten):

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

Kendi mesaj anahtarı ve yer tutucuları olan bir kural için `IPropertyValidator<T, TProperty>`
(ya da `IAsyncPropertyValidator<T, TProperty>`) arayüzünü uygulayıp `rule.SetValidator(new KuralIm())`
ile ekleyin; `Name` hem hata kodu hem mesaj anahtarıdır, `context.AppendArgument("Ad", değer)` ise
`{Ad}` yer tutucusunu doldurur.

Birden çok hata bildiren kontroller için `Custom` kullanın; `AddFailure("Quantity", "…")` geçerli
özelliğin bir alt üyesi için hata bildirir (`Lines[2].Quantity`):

```csharp
RuleForEach(x => x.Lines).Custom((line, context) =>
{
    if (line.Quantity <= 0) context.AddFailure("Quantity", "Miktar pozitif olmalıdır.");
    if (line.UnitPrice < 0) context.AddFailure("UnitPrice", "Birim fiyat negatif olamaz.");
});
```

## Yerelleştirme

Varsayılan mesajlar Türkçe ve İngilizcedir: dili `tr` olan bir `CultureInfo.CurrentUICulture`
Türkçe, diğer tüm kültürler İngilizce mesaj alır. Mesajlardaki sayılar `CultureInfo.CurrentCulture`
ile biçimlenir (Türkçede `1,5`).

Mesajları değiştirmek ya da dil eklemek için kendi `ILanguageManager`'ınızı, özellik görünen adları
için `DisplayNameResolver`'ı atayın (varsayılan olarak `CustomerCode`, `Customer Code` olarak görünür):

```csharp
ValidatorOptions.Global.LanguageManager = new MyLanguageManager(); // string GetString(string ruleKey, CultureInfo? culture = null)
ValidatorOptions.Global.DisplayNameResolver = (type, member, expression) => member?.Name switch
{
    "CustomerCode" => "Müşteri kodu",
    _ => ValidatorConfiguration.DefaultDisplayName(type, member, expression),
};
```

## Bağımlılık enjeksiyonu

```csharp
services.AddWeValidation(typeof(OrderValidator).Assembly);           // scoped IValidator<T>
services.AddValidatorsFromAssemblyContaining<OrderValidator>(ServiceLifetime.Singleton);
```

Taranan assembly'lerdeki soyut olmayan her `Validator<T>`, `IValidator<T>` olarak kaydedilir; aynı
assembly'yi iki kez taramak yeni kayıt eklemez.

## FluentValidation'dan geçiş

Çoğu doğrulayıcı, temel sınıfı ve `using` satırını değiştirerek taşınır.

| | FluentValidation | We.Validation |
|---|---|---|
| Temel sınıf | `AbstractValidator<T>` | `Validator<T>` |
| Namespace | `FluentValidation` | `We.Validation` |
| DI kaydı | `AddValidatorsFromAssembly(asm)` | `AddWeValidation(asm)` — yalnız `IValidator<T>` kaydedilir, somut tip kaydedilmez |
| Asenkron kural varken `Validate` | `AsyncValidatorInvokedSynchronouslyException` fırlatır | `InvalidOperationException` fırlatır |
| Varsayılan mesajlar | çok dilli | Türkçe ve İngilizce; diğerleri `ILanguageManager` ile |
| `ILanguageManager` | kültür tablolu sınıf | tek metot: `GetString(ruleKey, culture)` |
| `ValidationFailure` | `Severity`, `CustomState` … içeren değiştirilebilir sınıf | değişmez record: `PropertyName`, `ErrorMessage`, `ErrorCode`, `AttemptedValue`, `Severity` |
| Gizli değerleri saklama | — | `OmitAttemptedValue()` |
| Başka bir özellikle karşılaştırma (`Equal(x => x.Other)`) | hazır | `Must((x, v) => v == x.Other)` |
| `WithSeverity`, `OverridePropertyName`, `Custom` | hazır | aynı |
| `WithMessage(x => …)`, `WithState` | hazır | yok |
| T.C. kimlik no, VKN, IBAN, telefon | — | `TurkishIdentityNumber()`, `TurkishTaxNumber()`, `TurkishTaxOrIdentityNumber()`, `Iban()`, `TurkishPhoneNumber()` |
| Rule set'ler | `Validate(x, o => o.IncludeRuleSets("A"))` | aynı; iç doğrulayıcılar varsayılan kurallarını çalıştırır |
| `DependentRules`, `Transform`, `ClassLevelCascadeMode` | hazır | yok — `When`, `Include` ve `Cascade` kullanın |
| Kural düzeyinde `When` / `Unless` | önceki tüm kontrollere uygulanır | aynı |

## Katkı

Issue ve pull request'ler memnuniyetle karşılanır — bkz. [CONTRIBUTING.md](CONTRIBUTING.md).

## Lisans

[MIT](LICENSE) © 2026 Emre CIRIK
