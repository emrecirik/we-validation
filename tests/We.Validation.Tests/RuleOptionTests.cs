namespace We.Validation.Tests;

public class RuleOptionTests
{
    public RuleOptionTests() => Culture.Use("en-US");

    [Fact]
    public void WithSeverity_applies_to_the_last_check_only()
    {
        var result = Inline.For(v => v.RuleFor(x => x.Name).NotNull().MinimumLength(3).WithSeverity(Severity.Warning)).Validate(new Person { Name = "a" });
        Assert.Equal(Severity.Warning, result.Single().Severity);
        Assert.False(result.IsValid);
        var failure = Inline.For(v => v.RuleFor(x => x.Name).NotNull().WithSeverity(Severity.Info).MinimumLength(3)).Validate(new Person()).Single();
        Assert.Equal(Severity.Info, failure.Severity);
        Assert.Equal(Severity.Error, Inline.For(v => v.RuleFor(x => x.Name).NotNull()).Validate(new Person()).Single().Severity);
    }

    [Fact]
    public void OverridePropertyName_changes_paths_including_collections()
    {
        var failure = Inline.For(v => v.RuleFor(x => x.Name).NotNull().OverridePropertyName("customer_name")).Validate(new Person()).Single();
        Assert.Equal("customer_name", failure.PropertyName);
        Assert.Equal("'Name' must not be empty.", failure.ErrorMessage);
        var item = Inline.For(v => v.RuleForEach(x => x.Tags).NotEmpty().OverridePropertyName("etiket")).Validate(new Person { Tags = ["a", ""] }).Single();
        Assert.Equal("etiket[1]", item.PropertyName);
    }

    [Fact]
    public void Options_need_a_builder_from_RuleFor() =>
        Assert.Throws<NotSupportedException>(() => new FakeOptions().WithSeverity(Severity.Warning));

    [Fact]
    public void Custom_reports_every_added_failure()
    {
        var validator = Inline.For(v => v.RuleForEach(x => x.Addresses).Custom((address, context) =>
        {
            if (address is null) return;
            if (address.City is null) context.AddFailure("City", "City is required.");
            if (address.PostalCode is null) context.AddFailure("Postal code is required.");
        }).WithSeverity(Severity.Warning));
        var result = validator.Validate(new Person { Addresses = [new Address { City = "x", PostalCode = "1" }, new Address(), null] });
        Assert.Collection(result.Errors,
            f =>
            {
                Assert.Equal("Addresses[1].City", f.PropertyName);
                Assert.Equal("City is required.", f.ErrorMessage);
                Assert.Equal("Custom", f.ErrorCode);
                Assert.Equal(Severity.Warning, f.Severity);
                Assert.NotNull(f.AttemptedValue);
            },
            f => Assert.Equal(("Addresses[1]", "Postal code is required."), (f.PropertyName, f.ErrorMessage)));
    }

    [Fact]
    public void Custom_failures_respect_cascade_error_code_and_omitted_values()
    {
        var validator = Inline.For(v => v.RuleFor(x => x.Password).Cascade(CascadeMode.Stop)
            .Custom((_, context) => context.AddFailure("Too weak.")).WithErrorCode("Weak")
            .NotNull()
            .OmitAttemptedValue());
        var failure = validator.Validate(new Person { Password = "secret" }).Single();
        Assert.Equal(("Password", "Weak"), (failure.PropertyName, failure.ErrorCode));
        Assert.Null(failure.AttemptedValue);
        Assert.True(Inline.For(v => v.RuleFor(x => x.Name).Custom((_, _) => { })).Validate(new Person()).IsValid);
        Assert.Throws<ArgumentNullException>(() => Inline.For(v => v.RuleFor(x => x.Name).Custom((_, c) => c.AddFailure(null!))).Validate(new Person()));
    }

    private sealed class FakeOptions : IRuleBuilderOptions<Person, string>
    {
        public IRuleBuilderOptions<Person, string> SetValidator(IPropertyValidator<Person, string> validator) => this;
        public IRuleBuilderOptions<Person, string> WithMessage(string message) => this;
        public IRuleBuilderOptions<Person, string> WithErrorCode(string errorCode) => this;
        public IRuleBuilderOptions<Person, string> WithName(string displayName) => this;
        public IRuleBuilderOptions<Person, string> When(Func<Person, bool> predicate) => this;
        public IRuleBuilderOptions<Person, string> Unless(Func<Person, bool> predicate) => this;
        public IRuleBuilderOptions<Person, string> OmitAttemptedValue() => this;
    }
}
