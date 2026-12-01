using Domain.Enums;

namespace Domain.Entities;

// A product that can be purchased.
public class Product
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string Description { get; set; }
    public decimal Price { get; set; }
    public string Currency { get; set; }
    public PaymentType PaymentType { get; set; }
}
