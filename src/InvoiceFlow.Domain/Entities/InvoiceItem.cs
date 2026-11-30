namespace InvoiceFlow.Domain.Entities;

public sealed class InvoiceItem
{
    public InvoiceItem(string description, decimal quantity, decimal unitPrice)
        : this(Guid.NewGuid(), description, quantity, unitPrice)
    {
    }

    public InvoiceItem(Guid id, string description, decimal quantity, decimal unitPrice)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Invoice item ID cannot be empty.", nameof(id));
        }

        Id = id;
        Update(description, quantity, unitPrice);
    }

    public Guid Id { get; }
    public string Description { get; private set; } = string.Empty;
    public decimal Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal Subtotal => Quantity * UnitPrice;

    public void Update(string description, decimal quantity, decimal unitPrice)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            throw new ArgumentException("Invoice item description is required.", nameof(description));
        }

        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be greater than zero.");
        }

        if (unitPrice < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(unitPrice), "Unit price cannot be negative.");
        }

        Description = description.Trim();
        Quantity = quantity;
        UnitPrice = unitPrice;
    }
}
