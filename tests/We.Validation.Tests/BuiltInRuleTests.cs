using System.Text.RegularExpressions;

namespace We.Validation.Tests;

public class BuiltInRuleTests
{
    public BuiltInRuleTests() => Culture.Use("en-US");

    private static ValidationResult Run(Action<InlineValidator<Person>> rules, Person person) => Inline.For(rules).Validate(person);

    [Fact]
    public void NotNull_and_Null()
    {
        Assert.Equal("NotNull", Run(v => v.RuleFor(x => x.Name).NotNull(), new Person()).Single().ErrorCode);
        Assert.True(Run(v => v.RuleFor(x => x.Name).NotNull(), new Person { Name = "" }).IsValid);
        Assert.Equal("Null", Run(v => v.RuleFor(x => x.Name).Null(), new Person { Name = "a" }).Single().ErrorCode);
        Assert.True(Run(v => v.RuleFor(x => x.Name).Null(), new Person()).IsValid);
    }

    [Fact]
    public void NotEmpty_covers_strings_collections_and_defaults()
    {
        Assert.False(Run(v => v.RuleFor(x => x.Name).NotEmpty(), new Person { Name = "  " }).IsValid);
        Assert.False(Run(v => v.RuleFor(x => x.Name).NotEmpty(), new Person()).IsValid);
        Assert.True(Run(v => v.RuleFor(x => x.Name).NotEmpty(), new Person { Name = "a" }).IsValid);
        Assert.False(Run(v => v.RuleFor(x => x.Tags).NotEmpty(), new Person { Tags = [] }).IsValid);
        Assert.True(Run(v => v.RuleFor(x => x.Tags).NotEmpty(), new Person { Tags = ["a"] }).IsValid);
        Assert.False(Run(v => v.RuleFor(x => x.Numbers).NotEmpty(), new Person { Numbers = Enumerable.Empty<int>().Select(i => i) }).IsValid);
        Assert.True(Run(v => v.RuleFor(x => x.Numbers).NotEmpty(), new Person { Numbers = Enumerable.Range(1, 1).Select(i => i) }).IsValid);
        Assert.False(Run(v => v.RuleFor(x => x.Age).NotEmpty(), new Person()).IsValid);
        Assert.False(Run(v => v.RuleFor(x => x.Id).NotEmpty(), new Person()).IsValid);
        Assert.False(Run(v => v.RuleFor(x => x.BirthDate).NotEmpty(), new Person()).IsValid);
        Assert.True(Run(v => v.RuleFor(x => x.Id).NotEmpty(), new Person { Id = Guid.NewGuid() }).IsValid);
    }

    [Fact]
    public void Empty()
    {
        Assert.True(Run(v => v.RuleFor(x => x.Name).Empty(), new Person { Name = "" }).IsValid);
        Assert.Equal("Empty", Run(v => v.RuleFor(x => x.Name).Empty(), new Person { Name = "x" }).Single().ErrorCode);
    }

    [Fact]
    public void Equal_and_NotEqual()
    {
        Assert.True(Run(v => v.RuleFor(x => x.Name).Equal("a"), new Person { Name = "a" }).IsValid);
        var failure = Run(v => v.RuleFor(x => x.Name).Equal("a"), new Person { Name = "b" }).Single();
        Assert.Equal("'Name' must be equal to 'a'.", failure.ErrorMessage);
        Assert.True(Run(v => v.RuleFor(x => x.Age).NotEqual(5), new Person { Age = 4 }).IsValid);
        Assert.Equal("'Age' must not be equal to '5'.", Run(v => v.RuleFor(x => x.Age).NotEqual(5), new Person { Age = 5 }).Single().ErrorMessage);
    }

    [Fact]
    public void Length_rules()
    {
        Assert.True(Run(v => v.RuleFor(x => x.Name).Length(2, 3), new Person { Name = "ab" }).IsValid);
        Assert.True(Run(v => v.RuleFor(x => x.Name).Length(2, 3), new Person()).IsValid);
        Assert.Equal("'Name' must be between 2 and 3 characters. You entered 4 characters.",
            Run(v => v.RuleFor(x => x.Name).Length(2, 3), new Person { Name = "abcd" }).Single().ErrorMessage);
        Assert.Equal("Length", Run(v => v.RuleFor(x => x.Name).Length(2, 3), new Person { Name = "a" }).Single().ErrorCode);

        Assert.True(Run(v => v.RuleFor(x => x.Name).MinimumLength(2), new Person { Name = "ab" }).IsValid);
        Assert.Equal("The length of 'Name' must be at least 2 characters. You entered 1 characters.",
            Run(v => v.RuleFor(x => x.Name).MinimumLength(2), new Person { Name = "a" }).Single().ErrorMessage);

        Assert.True(Run(v => v.RuleFor(x => x.Name).MaximumLength(2), new Person { Name = "ab" }).IsValid);
        var max = Run(v => v.RuleFor(x => x.Name).MaximumLength(2), new Person { Name = "abc" }).Single();
        Assert.Equal("MaximumLength", max.ErrorCode);
        Assert.Equal("The length of 'Name' must be 2 characters or fewer. You entered 3 characters.", max.ErrorMessage);
        Assert.Equal("abc", max.AttemptedValue);

        Assert.Throws<ArgumentOutOfRangeException>(() => Inline.For(v => v.RuleFor(x => x.Name).Length(3, 2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Inline.For(v => v.RuleFor(x => x.Name).MaximumLength(-1)));
    }

    [Fact]
    public void Matches_with_pattern_and_regex()
    {
        Assert.True(Run(v => v.RuleFor(x => x.Name).Matches("^[A-Z]+$"), new Person { Name = "ABC" }).IsValid);
        Assert.True(Run(v => v.RuleFor(x => x.Name).Matches("^[A-Z]+$"), new Person()).IsValid);
        var failure = Run(v => v.RuleFor(x => x.Name).Matches(new Regex("^[A-Z]+$")).WithMessage("{RegularExpression}"), new Person { Name = "abc" }).Single();
        Assert.Equal("Matches", failure.ErrorCode);
        Assert.Equal("^[A-Z]+$", failure.ErrorMessage);
    }

    [Theory]
    [InlineData("a@b.com", true)]
    [InlineData(null, true)]
    [InlineData("ab.com", false)]
    [InlineData("@b.com", false)]
    [InlineData("a@", false)]
    [InlineData("a@b@c", false)]
    public void EmailAddress(string? email, bool valid) =>
        Assert.Equal(valid, Run(v => v.RuleFor(x => x.Email).EmailAddress(), new Person { Email = email }).IsValid);

    [Theory]
    [InlineData(6, true, true, false, false)]
    [InlineData(5, false, true, false, true)]
    [InlineData(4, false, false, true, true)]
    public void Comparisons(int age, bool gt, bool gte, bool lt, bool lte)
    {
        var p = new Person { Age = age };
        Assert.Equal(gt, Run(v => v.RuleFor(x => x.Age).GreaterThan(5), p).IsValid);
        Assert.Equal(gte, Run(v => v.RuleFor(x => x.Age).GreaterThanOrEqualTo(5), p).IsValid);
        Assert.Equal(lt, Run(v => v.RuleFor(x => x.Age).LessThan(5), p).IsValid);
        Assert.Equal(lte, Run(v => v.RuleFor(x => x.Age).LessThanOrEqualTo(5), p).IsValid);
    }

    [Fact]
    public void Comparison_messages_codes_and_nullable_values()
    {
        var failure = Run(v => v.RuleFor(x => x.Amount).GreaterThan(10.5m), new Person { Amount = 1 }).Single();
        Assert.Equal("GreaterThan", failure.ErrorCode);
        Assert.Equal("'Amount' must be greater than '10.5'.", failure.ErrorMessage);
        Assert.Equal("GreaterThanOrEqualTo", Run(v => v.RuleFor(x => x.Age).GreaterThanOrEqualTo(1), new Person()).Single().ErrorCode);
        Assert.Equal("LessThan", Run(v => v.RuleFor(x => x.Age).LessThan(-1), new Person()).Single().ErrorCode);
        Assert.Equal("LessThanOrEqualTo", Run(v => v.RuleFor(x => x.Age).LessThanOrEqualTo(-1), new Person()).Single().ErrorCode);
        Assert.True(Run(v => v.RuleFor(x => x.Score).GreaterThan(0), new Person()).IsValid);
        Assert.False(Run(v => v.RuleFor(x => x.Score).GreaterThan(0), new Person { Score = 0 }).IsValid);
    }

    [Theory]
    [InlineData(1, true, false)]
    [InlineData(2, true, true)]
    [InlineData(3, true, false)]
    [InlineData(0, false, false)]
    [InlineData(4, false, false)]
    public void Between(int age, bool inclusive, bool exclusive)
    {
        var p = new Person { Age = age };
        Assert.Equal(inclusive, Run(v => v.RuleFor(x => x.Age).InclusiveBetween(1, 3), p).IsValid);
        Assert.Equal(exclusive, Run(v => v.RuleFor(x => x.Age).ExclusiveBetween(1, 3), p).IsValid);
    }

    [Fact]
    public void Between_messages_and_argument_check()
    {
        Assert.Equal("'Age' must be between 1 and 3. You entered 5.", Run(v => v.RuleFor(x => x.Age).InclusiveBetween(1, 3), new Person { Age = 5 }).Single().ErrorMessage);
        Assert.Equal("ExclusiveBetween", Run(v => v.RuleFor(x => x.Age).ExclusiveBetween(1, 3), new Person { Age = 1 }).Single().ErrorCode);
        Assert.True(Run(v => v.RuleFor(x => x.Score).InclusiveBetween(1, 3), new Person()).IsValid);
        Assert.Throws<ArgumentOutOfRangeException>(() => Inline.For(v => v.RuleFor(x => x.Age).InclusiveBetween(3, 1)));
    }

    [Fact]
    public void IsInEnum()
    {
        Assert.True(Run(v => v.RuleFor(x => x.Status).IsInEnum(), new Person { Status = Status.Approved }).IsValid);
        var failure = Run(v => v.RuleFor(x => x.Status).IsInEnum(), new Person { Status = (Status)7 }).Single();
        Assert.Equal("IsInEnum", failure.ErrorCode);
        Assert.Equal("'Status' has a range of values which does not include '7'.", failure.ErrorMessage);
        Assert.True(Run(v => v.RuleFor(x => x.OptionalStatus).IsInEnum(), new Person()).IsValid);
        Assert.False(Run(v => v.RuleFor(x => x.OptionalStatus).IsInEnum(), new Person { OptionalStatus = (Status)9 }).IsValid);
        Assert.True(Run(v => v.RuleFor(x => x.Access).IsInEnum(), new Person { Access = Access.Read | Access.Write }).IsValid);
        Assert.False(Run(v => v.RuleFor(x => x.Access).IsInEnum(), new Person { Access = (Access)4 }).IsValid);
        Assert.True(Run(v => v.RuleFor(x => x.Signed).IsInEnum(), new Person { Signed = Signed.Minus }).IsValid);
        Assert.Throws<ArgumentException>(() => Inline.For(v => v.RuleFor(x => x.Age).IsInEnum()));
    }

    [Fact]
    public void Must_overloads()
    {
        Assert.True(Run(v => v.RuleFor(x => x.Age).Must(a => a > 1), new Person { Age = 2 }).IsValid);
        var failure = Run(v => v.RuleFor(x => x.Age).Must(a => a > 1), new Person { Age = 1 }).Single();
        Assert.Equal("Must", failure.ErrorCode);
        Assert.Equal("The specified condition was not met for 'Age'.", failure.ErrorMessage);
        Assert.False(Run(v => v.RuleFor(x => x.Age).Must((p, a) => p.Score == a), new Person { Age = 1, Score = 2 }).IsValid);
        Assert.True(Run(v => v.RuleFor(x => x.Age).Must((p, a) => p.Score == a), new Person { Age = 2, Score = 2 }).IsValid);
    }

    [Fact]
    public void Custom_property_validator_through_SetValidator()
    {
        var result = Run(v => v.RuleFor(x => x.Name).SetValidator(new StartsWithValidator("TR")), new Person { Name = "DE-1" });
        var failure = result.Single();
        Assert.Equal("StartsWith", failure.ErrorCode);
        Assert.Equal("The specified condition was not met for 'Name'.", failure.ErrorMessage);
        Assert.True(Run(v => v.RuleFor(x => x.Name).SetValidator(new StartsWithValidator("TR")), new Person { Name = "TR-1" }).IsValid);
        Assert.Equal("Name must start with TR", Run(v => v.RuleFor(x => x.Name).SetValidator(new StartsWithValidator("TR")).WithMessage("{PropertyPath} must start with {Prefix}"), new Person { Name = "x" }).Single().ErrorMessage);
    }

    private sealed class StartsWithValidator(string prefix) : IPropertyValidator<Person, string?>
    {
        public string Name => "StartsWith";

        public bool IsValid(ValidationContext<Person> context, string? value)
        {
            context.AppendArgument("Prefix", prefix);
            return value is not null && value.StartsWith(prefix, StringComparison.Ordinal);
        }
    }
}
