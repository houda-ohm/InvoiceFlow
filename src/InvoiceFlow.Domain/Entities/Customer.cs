using InvoiceFlow.Domain.Validation;

namespace InvoiceFlow.Domain.Entities;

public sealed class Customer
{
    public Customer(string name, string email, string? phone = null, string? address = null)
        : this(Guid.NewGuid(), name, email, phone, address)
    {
    }

    public Customer(Guid id, string name, string email, string? phone = null, string? address = null)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Customer ID cannot be empty.", nameof(id));
        }

        Id = id;
        UpdateDetails(name, email, phone, address);
    }

    public Guid Id { get; }
    public string Name { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string? Phone { get; private set; }
    public string? Address { get; private set; }

    public void UpdateDetails(string name, string email, string? phone = null, string? address = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Customer name is required.", nameof(name));
        }

        if (!CustomerEmailValidator.IsValid(email))
        {
            throw new ArgumentException(CustomerEmailValidator.ErrorMessage, nameof(email));
        }

        Name = name.Trim();
        Email = email.Trim();
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        Address = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
    }
}
