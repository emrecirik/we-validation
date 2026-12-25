namespace We.Validation.Tests;

public class TurkishRuleTests
{
    public TurkishRuleTests() => Culture.Use("en-US");

    private static ValidationResult Run(Action<InlineValidator<Person>> rules, Person person) => Inline.For(rules).Validate(person);

    private static bool Valid(Action<InlineValidator<Person>> rules, string? name) => Run(rules, new Person { Name = name }).IsValid;

    [Theory]
    [InlineData("10000000146", true)]
    [InlineData(null, true)]
    [InlineData("10000000147", false)] // wrong 11th digit
    [InlineData("10000000156", false)] // wrong 10th digit
    [InlineData("00000000146", false)] // starts with 0
    [InlineData("1000000014", false)]
    [InlineData("1000000014a", false)]
    [InlineData("", false)]
    public void TurkishIdentityNumber(string? value, bool expected) => Assert.Equal(expected, Valid(v => v.RuleFor(x => x.Name).TurkishIdentityNumber(), value));

    [Theory]
    [InlineData("1234567890", true)]
    [InlineData("0000000001", true)]
    [InlineData("9876543217", true)]
    [InlineData(null, true)]
    [InlineData("1234567891", false)]
    [InlineData("123456789", false)]
    [InlineData("123456789a", false)]
    public void TurkishTaxNumber(string? value, bool expected) => Assert.Equal(expected, Valid(v => v.RuleFor(x => x.Name).TurkishTaxNumber(), value));

    [Theory]
    [InlineData("1234567890", true)]
    [InlineData("10000000146", true)]
    [InlineData(null, true)]
    [InlineData("1234567891", false)]
    [InlineData("10000000147", false)]
    [InlineData("123456789012", false)]
    public void TurkishTaxOrIdentityNumber(string? value, bool expected) =>
        Assert.Equal(expected, Valid(v => v.RuleFor(x => x.Name).TurkishTaxOrIdentityNumber(), value));

    [Theory]
    [InlineData("5321234567", false, true)]
    [InlineData("0532 123 45 67", false, true)]
    [InlineData("+90 (532) 123-45-67", false, true)]
    [InlineData("905321234567", false, true)]
    [InlineData("0212 123 45 67", false, true)]
    [InlineData("0850 123 45 67", false, true)]
    [InlineData(null, false, true)]
    [InlineData("0212 123 45 67", true, false)]
    [InlineData("0532 123 45 67", true, true)]
    [InlineData("0132 123 45 67", false, false)] // no area code starts with 1
    [InlineData("0532 123 45 6", false, false)]
    [InlineData("0532 123 45 6x", false, false)]
    [InlineData("+1 532 123 45 67", false, false)]
    public void TurkishPhoneNumber(string? value, bool mobileOnly, bool expected) =>
        Assert.Equal(expected, Valid(v => v.RuleFor(x => x.Name).TurkishPhoneNumber(mobileOnly), value));

    [Theory]
    [InlineData("TR330006100519786457841326", true)]
    [InlineData("TR33 0006 1005 1978 6457 8413 26", true)]
    [InlineData("tr330006100519786457841326", true)]
    [InlineData("GB82WEST12345698765432", true)]
    [InlineData(null, true)]
    [InlineData("TR340006100519786457841326", false)] // wrong check digits
    [InlineData("TR3300061005197864578413", false)] // TR must have 26 characters
    [InlineData("GB82WEST1234569876543!", false)]
    [InlineData("1B82WEST12345698765432", false)]
    [InlineData("GBX2WEST12345698765432", false)]
    [InlineData("GB82", false)]
    public void Iban(string? value, bool expected) => Assert.Equal(expected, Valid(v => v.RuleFor(x => x.Name).Iban(), value));

    [Theory]
    [InlineData("4111111111111111", true)]
    [InlineData("4111 1111 1111 1111", true)]
    [InlineData("4111-1111-1111-1111", true)]
    [InlineData(null, true)]
    [InlineData("4111111111111112", false)]
    [InlineData("411111111111", false)]
    [InlineData("4111x11111111111", false)]
    public void CreditCard(string? value, bool expected) => Assert.Equal(expected, Valid(v => v.RuleFor(x => x.Name).CreditCard(), value));

    [Fact]
    public void Rules_use_their_name_as_error_code_and_Turkish_messages()
    {
        Culture.Use("tr-TR");
        var failure = Run(v => v.RuleFor(x => x.Name).TurkishIdentityNumber().WithName("TCKN"), new Person { Name = "1" }).Single();
        Assert.Equal("TurkishIdentityNumber", failure.ErrorCode);
        Assert.Equal("'TCKN' geçerli bir T.C. kimlik numarası değil.", failure.ErrorMessage);
        Assert.Equal("TurkishTaxNumber", Run(v => v.RuleFor(x => x.Name).TurkishTaxNumber(), new Person { Name = "1" }).Single().ErrorCode);
        Assert.Equal("Iban", Run(v => v.RuleFor(x => x.Name).Iban(), new Person { Name = "1" }).Single().ErrorCode);
        Assert.Equal("TurkishTaxOrIdentityNumber", Run(v => v.RuleFor(x => x.Name).TurkishTaxOrIdentityNumber(), new Person { Name = "1" }).Single().ErrorCode);
        Assert.Equal("TurkishPhoneNumber", Run(v => v.RuleFor(x => x.Name).TurkishPhoneNumber(), new Person { Name = "1" }).Single().ErrorCode);
        Assert.Equal("CreditCard", Run(v => v.RuleFor(x => x.Name).CreditCard(), new Person { Name = "1" }).Single().ErrorCode);
    }
}
