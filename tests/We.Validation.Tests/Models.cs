using System.Globalization;

namespace We.Validation.Tests;

public enum Status { Draft = 0, Approved = 1 }

[Flags]
public enum Access { None = 0, Read = 1, Write = 2 }

public enum Signed : long { Minus = -1, Zero = 0 }

public sealed class Person
{
    public string? Name { get; set; }
    public string? Email { get; set; }
    public string? Password { get; set; }
    public int Age { get; set; }
    public int? Score { get; set; }
    public decimal Amount { get; set; }
    public decimal? OptionalAmount { get; set; }
    public Guid Id { get; set; }
    public DateTime BirthDate { get; set; }
    public Status Status { get; set; }
    public Status? OptionalStatus { get; set; }
    public Access Access { get; set; }
    public Signed Signed { get; set; }
    public List<string>? Tags { get; set; }
    public IEnumerable<int>? Numbers { get; set; }
    public Address? Address { get; set; }
    public List<Address?>? Addresses { get; set; }
}

public sealed class Address
{
    public string? City { get; set; }
    public string? PostalCode { get; set; }
    public List<string>? Lines { get; set; }
}

internal static class Culture
{
    public static void Use(string name) => CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = new CultureInfo(name);
}

internal static class Inline
{
    public static InlineValidator<Person> For(Action<InlineValidator<Person>> rules)
    {
        var validator = new InlineValidator<Person>();
        rules(validator);
        return validator;
    }

    public static ValidationFailure Single(this ValidationResult result) => Assert.Single(result.Errors);
}
