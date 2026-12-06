using System.Globalization;
using We.Validation;

var order = new Order
{
    Number = "",
    CustomerEmail = "not-an-email",
    Customer = new Customer { Code = "C-000000000000001", Name = "Kalem Yazılım", TaxNumber = "12345" },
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
