# Changelog

All notable changes to this project are documented in this file. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses
[Semantic Versioning](https://semver.org/).

## [Unreleased]

## 0.3.0 — 2026-12-25

### Added

- Rule sets: `RuleSet("Create", () => …)` in validators, selected with `validator.Validate(x, o => o.IncludeRuleSets("Create"))` /
  `ValidateAsync(x, o => …, ct)`; `IncludeRulesNotInRuleSet()`, `IncludeAllRuleSets()` and the `"default"` name. A plain
  `Validate` runs only the rules outside every rule set; `Include`d validators use the same selection.
- `TurkishTaxOrIdentityNumber()`: a valid VKN or T.C. kimlik no, as required on an invoice.
- `TurkishPhoneNumber(mobileOnly)`: Turkish landline and mobile numbers with an optional `0`, `90` or `+90` prefix.

## 0.2.0 — 2026-12-25

### Added

- Turkish identifiers: `TurkishIdentityNumber()` (T.C. kimlik no) and `TurkishTaxNumber()` (VKN) with check-digit validation.
- `Iban()` (ISO 13616 mod-97; Turkish IBANs must have 26 characters) and `CreditCard()` (Luhn).
- `Custom((value, context) => …)` with `ValidationContext<T>.AddFailure(…)` to report several failures from one rule.
- `WithSeverity(Severity)` and `ValidationFailure.Severity` (`Error` by default).
- `OverridePropertyName("…")` to change the path reported by a rule.

## 0.1.3 — 2026-12-25

### Changed

- README and sample use a neutral example customer name; no code changes.

## 0.1.2 — 2026-12-07

### Changed

- NuGet package ID is now `WeValidation` (the `We.` prefix is reserved on nuget.org). The namespace stays `We.Validation`; no code changes.

## 0.1.1 — 2026-12-07

### Fixed

- First nuget.org release: 0.1.0 could not be published (nuget.org reported the version as already existing); no code changes.
- Release workflow fails when nuget.org rejects the push instead of silently skipping it.

## 0.1.0 — 2026-12-06

### Added

- `Validator<T>` with `RuleFor`, `RuleForEach`, `When` / `Unless` blocks, `Include` and a
  validator-wide `RuleLevelCascadeMode`; `InlineValidator<T>` for rules declared from outside.
- Built-in rules: `NotNull`, `Null`, `NotEmpty`, `Empty`, `Equal`, `NotEqual`, `Length`,
  `MinimumLength`, `MaximumLength`, `Matches`, `EmailAddress`, `GreaterThan`,
  `GreaterThanOrEqualTo`, `LessThan`, `LessThanOrEqualTo`, `InclusiveBetween`, `ExclusiveBetween`,
  `PrecisionScale` (decimal and decimal?), `IsInEnum` (including `[Flags]`), `Must`, `MustAsync`,
  `SetValidator` and `ChildRules`.
- Modifiers: `WithMessage` (with `{PropertyName}`, `{PropertyValue}`, `{MaxLength}`,
  `{ComparisonValue}` … placeholders), `WithErrorCode`, `WithName`, per-rule `When` / `Unless`,
  `Cascade` and `OmitAttemptedValue` for secrets.
- Property paths for nested objects and collections: `Customer.Code`, `Lines[2].Quantity`. A
  `null` nested object or collection is skipped, not a `NullReferenceException`.
- Asynchronous rules through `ValidateAsync`; `Validate` throws `InvalidOperationException` when a
  validator (or a nested or included one) has an asynchronous rule.
- English and Turkish default messages, picked from `CultureInfo.CurrentUICulture`; replace them
  with `ValidatorOptions.Global.LanguageManager` and the display names with
  `ValidatorOptions.Global.DisplayNameResolver`.
- `services.AddWeValidation(assemblies)` and `services.AddValidatorsFromAssemblyContaining<T>()`
  register every validator as `IValidator<T>` (scoped by default).
- Targets .NET 8 and .NET 10; the only dependency is
  `Microsoft.Extensions.DependencyInjection.Abstractions`.
