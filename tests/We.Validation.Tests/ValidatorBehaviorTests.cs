namespace We.Validation.Tests;

public class ValidatorBehaviorTests
{
    public ValidatorBehaviorTests() => Culture.Use("en-US");

    private sealed class AddressValidator : Validator<Address>
    {
        public AddressValidator()
        {
            RuleFor(x => x.City).NotEmpty();
            RuleForEach(x => x.Lines).MaximumLength(3);
        }
    }

    private sealed class CascadeValidator : Validator<Person>
    {
        public CascadeValidator(CascadeMode mode)
        {
            RuleLevelCascadeMode = mode;
            RuleFor(x => x.Name).NotNull().MinimumLength(3).Must(_ => false);
        }
    }

    [Fact]
    public void Cascade_continue_reports_every_failure_and_stop_only_the_first()
    {
        var person = new Person { Name = "a" };
        Assert.Equal(2, new CascadeValidator(CascadeMode.Continue).Validate(person).Errors.Count);
        Assert.Equal("MinimumLength", Assert.Single(new CascadeValidator(CascadeMode.Stop).Validate(person).Errors).ErrorCode);
    }

    [Fact]
    public void Rule_cascade_overrides_validator_default()
    {
        var validator = Inline.For(v => v.RuleFor(x => x.Name).Cascade(CascadeMode.Stop).NotEmpty().MinimumLength(3));
        Assert.Equal("NotEmpty", validator.Validate(new Person { Name = "" }).Single().ErrorCode);
        validator.RuleLevelCascadeMode = CascadeMode.Stop;
        var continuing = Inline.For(v => v.RuleFor(x => x.Name).Cascade(CascadeMode.Continue).NotEmpty().MinimumLength(3));
        continuing.RuleLevelCascadeMode = CascadeMode.Stop;
        Assert.Equal(2, continuing.Validate(new Person { Name = "" }).Errors.Count);
    }

    [Fact]
    public void Rule_level_When_and_Unless_apply_to_preceding_checks()
    {
        var validator = Inline.For(v =>
        {
            v.RuleFor(x => x.Name).NotEmpty().MinimumLength(5).When(x => x.Age > 18);
            v.RuleFor(x => x.Email).NotEmpty().Unless(x => x.Age > 18);
        });
        Assert.Equal("Email", validator.Validate(new Person { Age = 10 }).Single().PropertyName);
        var adult = validator.Validate(new Person { Age = 20, Name = "" });
        Assert.All(adult.Errors, e => Assert.Equal("Name", e.PropertyName));
        Assert.Equal(2, adult.Errors.Count);
    }

    [Fact]
    public void Validator_level_When_and_Unless_including_nesting()
    {
        var validator = Inline.For(v =>
        {
            v.When(x => x.Age > 18, () =>
            {
                v.RuleFor(x => x.Name).NotEmpty();
                v.When(x => x.Score is not null, () => v.RuleFor(x => x.Score).GreaterThan(10));
            });
            v.Unless(x => x.Age > 18, () => v.RuleFor(x => x.Email).NotEmpty());
        });
        Assert.Equal(["Email"], validator.Validate(new Person { Age = 1 }).Errors.Select(e => e.PropertyName));
        Assert.Equal(["Name"], validator.Validate(new Person { Age = 20 }).Errors.Select(e => e.PropertyName));
        Assert.Equal(["Name", "Score"], validator.Validate(new Person { Age = 20, Score = 1 }).Errors.Select(e => e.PropertyName));
    }

    [Fact]
    public void Nested_validator_prefixes_paths_and_skips_null()
    {
        var validator = Inline.For(v => v.RuleFor(x => x.Address).SetValidator(new AddressValidator()));
        Assert.True(validator.Validate(new Person()).IsValid);
        var result = validator.Validate(new Person { Address = new Address { Lines = ["ok", "too long"] } });
        Assert.Equal(["Address.City", "Address.Lines[1]"], result.Errors.Select(e => e.PropertyName));
    }

    [Fact]
    public void Nested_member_expression_gives_dotted_path()
    {
        var validator = Inline.For(v => v.RuleFor(x => x.Address!.City).NotEmpty());
        var failure = validator.Validate(new Person { Address = new Address() }).Single();
        Assert.Equal("Address.City", failure.PropertyName);
        Assert.Equal("'City' must not be empty.", failure.ErrorMessage);
    }

    [Fact]
    public void Collection_rules_use_indexed_paths_and_skip_null_collection_and_elements()
    {
        var validator = Inline.For(v =>
        {
            v.RuleForEach(x => x.Tags).NotEmpty();
            v.RuleForEach(x => x.Addresses).SetValidator(new AddressValidator());
        });
        Assert.True(validator.Validate(new Person()).IsValid);
        var result = validator.Validate(new Person
        {
            Tags = ["a", "", "b"],
            Addresses = [new Address { City = "Ankara" }, null, new Address()],
        });
        Assert.Equal(["Tags[1]", "Addresses[2].City"], result.Errors.Select(e => e.PropertyName));
        Assert.Equal("'Tags' must not be empty.", result.Errors[0].ErrorMessage);
    }

    [Fact]
    public void ChildRules_validate_inline_with_prefixed_paths()
    {
        var validator = Inline.For(v => v.RuleFor(x => x.Address).ChildRules(a =>
        {
            a.RuleFor(x => x.City).NotEmpty();
            a.RuleFor(x => x.PostalCode).Length(5, 5);
        }));
        Assert.True(validator.Validate(new Person()).IsValid);
        var result = validator.Validate(new Person { Address = new Address { PostalCode = "1" } });
        Assert.Equal(["Address.City", "Address.PostalCode"], result.Errors.Select(e => e.PropertyName));
    }

    [Fact]
    public void Include_merges_rules_and_respects_When()
    {
        var names = Inline.For(v => v.RuleFor(x => x.Name).NotEmpty());
        var validator = Inline.For(v =>
        {
            v.Include(names);
            v.When(x => x.Age > 0, () => v.Include(Inline.For(i => i.RuleFor(x => x.Email).NotEmpty())));
        });
        Assert.Equal(["Name"], validator.Validate(new Person()).Errors.Select(e => e.PropertyName));
        Assert.Equal(["Name", "Email"], validator.Validate(new Person { Age = 1 }).Errors.Select(e => e.PropertyName));
    }

    [Fact]
    public async Task Async_rules_run_in_ValidateAsync_and_Validate_throws()
    {
        var validator = Inline.For(v => v.RuleFor(x => x.Name).MustAsync(async (name, ct) =>
        {
            await Task.Yield();
            return name == "free";
        }));
        Assert.Throws<InvalidOperationException>(() => validator.Validate(new Person()));
        var failure = (await validator.ValidateAsync(new Person { Name = "taken" }, TestContext.Current.CancellationToken)).Single();
        Assert.Equal("MustAsync", failure.ErrorCode);
        Assert.True((await validator.ValidateAsync(new Person { Name = "free" }, TestContext.Current.CancellationToken)).IsValid);
    }

    [Fact]
    public async Task Async_rule_with_instance_and_sync_rules_together()
    {
        var validator = Inline.For(v =>
        {
            v.RuleFor(x => x.Age).GreaterThan(0);
            v.RuleFor(x => x.Name).MustAsync((p, name, _) => Task.FromResult(p.Age > 1 && name is not null));
        });
        var result = await validator.ValidateAsync(new Person(), TestContext.Current.CancellationToken);
        Assert.Equal(["Age", "Name"], result.Errors.Select(e => e.PropertyName));
    }

    [Fact]
    public void Async_rules_in_nested_or_included_validators_also_block_Validate()
    {
        var asyncAddress = new InlineValidator<Address>();
        asyncAddress.RuleFor(x => x.City).MustAsync((_, _) => Task.FromResult(true));
        Assert.Throws<InvalidOperationException>(() => Inline.For(v => v.RuleFor(x => x.Address).SetValidator(asyncAddress)).Validate(new Person()));
        var asyncPerson = Inline.For(v => v.RuleFor(x => x.Name).MustAsync((_, _) => Task.FromResult(true)));
        Assert.Throws<InvalidOperationException>(() => Inline.For(v => v.Include(asyncPerson)).Validate(new Person()));
    }

    [Fact]
    public void Async_check_called_synchronously_throws()
    {
        IPropertyValidator<Person, string?>? captured = null;
        var spy = new CaptureBuilder(v => captured = v);
        spy.MustAsync((_, _) => Task.FromResult(true));
        Assert.Throws<InvalidOperationException>(() => captured!.IsValid(null!, "x"));
    }

    [Fact]
    public async Task Nested_async_validator_runs_through_ValidateAsync()
    {
        var asyncAddress = new InlineValidator<Address>();
        asyncAddress.RuleFor(x => x.City).MustAsync((city, _) => Task.FromResult(city == "Bursa"));
        var validator = Inline.For(v => v.RuleFor(x => x.Address).SetValidator(asyncAddress));
        var result = await validator.ValidateAsync(new Person { Address = new Address { City = "Izmir" } }, TestContext.Current.CancellationToken);
        Assert.Equal("Address.City", result.Single().PropertyName);
    }

    [Fact]
    public void Recursive_validator_does_not_loop()
    {
        var validator = new InlineValidator<Node>();
        validator.RuleFor(x => x.Name).NotEmpty();
        validator.RuleForEach(x => x.Children).SetValidator(validator);
        var result = validator.Validate(new Node { Name = "root", Children = [new Node { Children = [new Node()] }] });
        Assert.Equal(["Children[0].Name", "Children[0].Children[0].Name"], result.Errors.Select(e => e.PropertyName));
    }

    [Fact]
    public async Task Cancellation_is_honoured()
    {
        var validator = Inline.For(v => v.RuleFor(x => x.Name).NotEmpty());
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => validator.ValidateAsync(new Person(), cts.Token));
    }

    [Fact]
    public void OmitAttemptedValue_hides_secrets_including_nested_failures()
    {
        var validator = Inline.For(v =>
        {
            v.RuleFor(x => x.Password).MinimumLength(8).OmitAttemptedValue();
            v.RuleFor(x => x.Address).ChildRules(a => a.RuleFor(x => x.City).MaximumLength(1)).OmitAttemptedValue();
            v.RuleFor(x => x.Name).MaximumLength(1);
        });
        var result = validator.Validate(new Person { Password = "secret", Name = "visible", Address = new Address { City = "hidden" } });
        Assert.Null(result.Errors[0].AttemptedValue);
        Assert.Null(result.Errors[1].AttemptedValue);
        Assert.Equal("visible", result.Errors[2].AttemptedValue);
    }

    [Fact]
    public void Modifier_before_any_rule_throws()
    {
        var validator = new InlineValidator<Person>();
        var builder = (IRuleBuilderOptions<Person, string?>)validator.RuleFor(x => x.Name);
        Assert.Throws<InvalidOperationException>(() => builder.WithMessage("x"));
    }

    [Fact]
    public async Task Non_generic_interface_and_argument_checks()
    {
        IValidator validator = Inline.For(v => v.RuleFor(x => x.Name).NotEmpty());
        Assert.True(validator.CanValidate(typeof(Person)));
        Assert.False(validator.CanValidate(typeof(Address)));
        Assert.False((await validator.ValidateAsync((object)new Person(), TestContext.Current.CancellationToken)).IsValid);
        await Assert.ThrowsAsync<ArgumentException>(() => validator.ValidateAsync(new Address(), TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentNullException>(() => validator.ValidateAsync(null!, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => ((IValidator<Person>)validator).Validate(null!));
    }

    [Fact]
    public async Task ValidateAndThrow_variants()
    {
        var validator = Inline.For(v => v.RuleFor(x => x.Name).NotEmpty());
        var ex = await Assert.ThrowsAsync<ValidationException>(() => validator.ValidateAndThrowAsync(new Person(), TestContext.Current.CancellationToken));
        Assert.Equal("Name", Assert.Single(ex.Errors).PropertyName);
        Assert.Contains("Name: 'Name' must not be empty.", ex.Message);
        Assert.Throws<ValidationException>(() => validator.ValidateAndThrow(new Person()));
        await validator.ValidateAndThrowAsync(new Person { Name = "ok" }, TestContext.Current.CancellationToken);
        validator.ValidateAndThrow(new Person { Name = "ok" });
    }

    [Fact]
    public void ValidationResult_ToDictionary_groups_by_path()
    {
        var validator = Inline.For(v =>
        {
            v.RuleFor(x => x.Name).NotEmpty().MinimumLength(2);
            v.RuleFor(x => x.Email).NotEmpty();
        });
        var dictionary = validator.Validate(new Person { Name = "" }).ToDictionary();
        Assert.Equal(2, dictionary["Name"].Length);
        Assert.Single(dictionary["Email"]);
        Assert.True(new ValidationResult().IsValid);
    }

    [Fact]
    public void Non_member_expression_falls_back_to_Value_or_WithName()
    {
        var validator = Inline.For(v => v.RuleFor(x => x.Age + 1).GreaterThan(5));
        var failure = validator.Validate(new Person()).Single();
        Assert.Equal("", failure.PropertyName);
        Assert.Equal("'Value' must be greater than '5'.", failure.ErrorMessage);
        var named = Inline.For(v => v.RuleFor(x => x.Age + 1).GreaterThan(5).WithName("Age plus one"));
        Assert.Equal("'Age plus one' must be greater than '5'.", named.Validate(new Person()).Single().ErrorMessage);
    }

    [Fact]
    public void SetValidator_on_a_foreign_builder_is_rejected()
    {
        var builder = new CaptureBuilder(_ => { });
        Assert.Throws<NotSupportedException>(() => builder.SetValidator(new InlineValidator<string>()));
    }

    public sealed class Node
    {
        public string? Name { get; set; }
        public List<Node>? Children { get; set; }
    }

    private sealed class CaptureBuilder(Action<IPropertyValidator<Person, string?>> capture) : IRuleBuilder<Person, string?>
    {
        public IRuleBuilderOptions<Person, string?> SetValidator(IPropertyValidator<Person, string?> validator)
        {
            capture(validator);
            return null!;
        }
    }
}
