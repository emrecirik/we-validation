# Contributing

Thanks for considering a contribution to `We.Validation`.

## Setup

You need the .NET 10 SDK (see `global.json`) and the .NET 8 runtime for the net8.0 test run.

```bash
dotnet restore
```

## Development loop

```bash
dotnet build -c Release                                   # library, tests and sample
dotnet test -c Release --collect:"XPlat Code Coverage"   # unit tests on net8.0 and net10.0
dotnet run --project samples/We.Validation.Sample         # see the messages in Turkish and English
dotnet pack -c Release -o artifacts                       # the NuGet package
```

## Guidelines

- The public API in `src/We.Validation` is a contract for its consumers: add, don't rename or
  remove. A breaking change needs a major version and a CHANGELOG entry that says so.
- No new dependencies. The library depends on `Microsoft.Extensions.DependencyInjection.Abstractions`
  only, and should stay that way.
- No per-validation reflection: expressions are parsed and compiled once, when the rule is declared.
- A new rule is an extension method in `RuleBuilderExtensions` whose name is also its error code
  and message key; add the message to **both** the English and the Turkish table in
  `Localization.cs`, written as a native speaker would say it.
- Every public member has an English XML doc comment — the build fails without one
  (`TreatWarningsAsErrors`).
- Comments and identifiers are in English.
- Add or update tests in `tests/We.Validation.Tests` for any behavioral change, using xunit and
  `Assert` only. Line coverage of `src` stays at 90% or above.
- Run `dotnet build -c Release` and `dotnet test -c Release` before opening a PR — both must be
  clean. CI runs build, test and pack on Windows and Ubuntu.

## Reporting issues

Please include: .NET version, `We.Validation` version, a minimal reproduction (the model, the
validator and the input), and the expected vs. actual failures.
