namespace We.Validation.Tests;

public class RuleSetTests
{
    public RuleSetTests() => Culture.Use("en-US");

    private sealed class PersonValidator : Validator<Person>
    {
        public PersonValidator()
        {
            RuleFor(x => x.Name).NotEmpty();
            RuleSet("Create", () => RuleFor(x => x.Email).NotEmpty());
            RuleSet("Update, Admin", () => RuleFor(x => x.Age).GreaterThan(0));
        }
    }

    private static string[] Paths(ValidationResult result) => result.Errors.Select(e => e.PropertyName).ToArray();

    private static readonly PersonValidator Validator = new();

    [Fact]
    public void Plain_validate_runs_only_rules_outside_rule_sets()
    {
        Assert.Equal(["Name"], Paths(Validator.Validate(new Person())));
    }

    [Fact]
    public void Selected_rule_sets_run_without_the_default_rules()
    {
        Assert.Equal(["Email"], Paths(Validator.Validate(new Person(), o => o.IncludeRuleSets("create"))));
        Assert.Equal(["Age"], Paths(Validator.Validate(new Person(), o => o.IncludeRuleSets("Admin"))));
        Assert.Equal(["Email", "Age"], Paths(Validator.Validate(new Person(), o => o.IncludeRuleSets("Create", "Update"))));
        Assert.Empty(Paths(Validator.Validate(new Person(), o => o.IncludeRuleSets("Missing"))));
    }

    [Fact]
    public void Default_rules_and_all_rule_sets_can_be_added()
    {
        Assert.Equal(["Name", "Email"], Paths(Validator.Validate(new Person(), o => o.IncludeRuleSets("Create").IncludeRulesNotInRuleSet())));
        Assert.Equal(["Name", "Email"], Paths(Validator.Validate(new Person(), o => o.IncludeRuleSets("Create", ValidationStrategy.DefaultRuleSet))));
        Assert.Equal(["Name", "Email", "Age"], Paths(Validator.Validate(new Person(), o => o.IncludeAllRuleSets())));
    }

    [Fact]
    public async Task Async_validation_and_includes_use_the_same_selection()
    {
        var outer = Inline.For(v =>
        {
            v.Include(Validator);
            v.RuleSet("Create", () => v.RuleFor(x => x.Password).MustAsync((p, _) => Task.FromResult(p is not null)));
        });
        var result = await outer.ValidateAsync(new Person(), o => o.IncludeRuleSets("Create"), TestContext.Current.CancellationToken);
        Assert.Equal(["Email", "Password"], Paths(result));
        Assert.Equal(["Name"], Paths(await outer.ValidateAsync(new Person(), TestContext.Current.CancellationToken)));
        Assert.Throws<InvalidOperationException>(() => outer.Validate(new Person(), o => o.IncludeRuleSets("Create")));
    }

    [Fact]
    public void Rule_sets_combine_with_When_and_nest()
    {
        var validator = Inline.For(v => v.When(x => x.Age > 0, () => v.RuleSet("A", () =>
        {
            v.RuleFor(x => x.Name).NotNull();
            v.RuleSet("B", () => v.RuleFor(x => x.Email).NotNull());
        })));
        Assert.Empty(Paths(validator.Validate(new Person(), o => o.IncludeAllRuleSets())));
        Assert.Equal(["Name", "Email"], Paths(validator.Validate(new Person { Age = 1 }, o => o.IncludeRuleSets("A"))));
        Assert.Equal(["Email"], Paths(validator.Validate(new Person { Age = 1 }, o => o.IncludeRuleSets("B"))));
    }

    [Fact]
    public async Task Arguments_are_checked()
    {
        var inline = new InlineValidator<Person>();
        Assert.Throws<ArgumentException>(() => inline.RuleSet(" ", () => { }));
        Assert.Throws<ArgumentNullException>(() => inline.RuleSet("A", null!));
        Assert.Throws<ArgumentNullException>(() => Validator.Validate(new Person(), null!));
        Assert.Throws<ArgumentNullException>(() => Validator.Validate(new Person(), o => o.IncludeRuleSets(null!)));
        Assert.Throws<ArgumentNullException>(() => Validator.Validate(null!, o => o.IncludeAllRuleSets()));
        Assert.Throws<NotSupportedException>(() => new OtherValidator().Validate(new Person(), o => o.IncludeAllRuleSets()));
        await Assert.ThrowsAsync<ArgumentNullException>(() => Validator.ValidateAsync(null!, o => o.IncludeAllRuleSets(), TestContext.Current.CancellationToken));
    }

    private sealed class OtherValidator : IValidator<Person>
    {
        public bool CanValidate(Type t) => true;
        public ValidationResult Validate(Person instance) => new();
        public Task<ValidationResult> ValidateAsync(Person instance, CancellationToken cancellationToken = default) => Task.FromResult(new ValidationResult());
        public Task<ValidationResult> ValidateAsync(object instance, CancellationToken ct = default) => Task.FromResult(new ValidationResult());
    }
}
