namespace We.Validation.Tests;

public class PrecisionScaleTests
{
    public PrecisionScaleTests() => Culture.Use("en-US");

    private static bool IsValid(decimal amount, int precision, int scale, bool ignoreTrailingZeros) =>
        Inline.For(v => v.RuleFor(x => x.Amount).PrecisionScale(precision, scale, ignoreTrailingZeros)).Validate(new Person { Amount = amount }).IsValid;

    [Theory]
    [InlineData("123.45", 5, 2, false, true)]
    [InlineData("1234.5", 5, 2, false, false)]   // 4 integer digits, only 3 allowed
    [InlineData("123.456", 5, 2, false, false)]  // 3 decimals
    [InlineData("-123.45", 5, 2, false, true)]   // sign does not count
    [InlineData("-1234.5", 5, 2, false, false)]
    [InlineData("0", 5, 2, false, true)]
    [InlineData("0.01", 2, 2, false, true)]
    [InlineData("1.00", 2, 2, false, false)]     // one integer digit, none allowed
    [InlineData("12.500", 4, 2, false, false)]   // trailing zeros count as decimals
    [InlineData("12.500", 4, 2, true, true)]     // ...unless ignored
    [InlineData("-12.500", 4, 2, true, true)]
    [InlineData("12.5001", 4, 2, true, false)]
    [InlineData("100", 3, 0, true, true)]        // integer zeros are not trailing decimals
    [InlineData("1000", 3, 0, true, false)]
    public void Checks_digits_and_decimals(string amount, int precision, int scale, bool ignoreTrailingZeros, bool valid) =>
        Assert.Equal(valid, IsValid(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), precision, scale, ignoreTrailingZeros));

    [Fact]
    public void Message_has_expected_and_actual_digits()
    {
        var failure = Inline.For(v => v.RuleFor(x => x.Amount).PrecisionScale(4, 2, false)).Validate(new Person { Amount = 123.456m }).Single();
        Assert.Equal("PrecisionScale", failure.ErrorCode);
        Assert.Equal("'Amount' must not be more than 4 digits in total, with allowance for 2 decimals. 6 digits and 3 decimals were found.", failure.ErrorMessage);
    }

    [Fact]
    public void Nullable_decimal_skips_null()
    {
        var validator = Inline.For(v => v.RuleFor(x => x.OptionalAmount).PrecisionScale(4, 2, true));
        Assert.True(validator.Validate(new Person()).IsValid);
        Assert.True(validator.Validate(new Person { OptionalAmount = 12.10m }).IsValid);
        Assert.False(validator.Validate(new Person { OptionalAmount = 123.1m }).IsValid);
    }

    [Fact]
    public void Rejects_invalid_configuration()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Inline.For(v => v.RuleFor(x => x.Amount).PrecisionScale(2, 3, false)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Inline.For(v => v.RuleFor(x => x.Amount).PrecisionScale(2, -1, false)));
    }
}
