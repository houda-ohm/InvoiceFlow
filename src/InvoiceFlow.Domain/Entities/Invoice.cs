using InvoiceFlow.Domain.Enums;

namespace InvoiceFlow.Domain.Entities;

public sealed class Invoice
{
    private readonly List<InvoiceItem> _items = [];

    public Invoice(string invoiceNumber, Customer customer, DateTime issueDate, DateTime dueDate)
        : this(Guid.NewGuid(), invoiceNumber, customer, issueDate, dueDate)
    {
    }

    public Invoice(Guid id, string invoiceNumber, Customer customer, DateTime issueDate, DateTime dueDate)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Invoice ID cannot be empty.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(invoiceNumber))
        {
            throw new ArgumentException("Invoice number is required.", nameof(invoiceNumber));
        }

        Customer = customer ?? throw new ArgumentNullException(nameof(customer), "Invoice customer is required.");
        if (customer.Id == Guid.Empty)
        {
            throw new ArgumentException("Invoice customer must have a valid ID.", nameof(customer));
        }

        if (dueDate < issueDate)
        {
            throw new ArgumentException("Due date cannot be earlier than issue date.", nameof(dueDate));
        }

        Id = id;
        InvoiceNumber = invoiceNumber.Trim();
        CustomerId = customer.Id;
        IssueDate = issueDate;
        DueDate = dueDate;
        Status = InvoiceStatus.Draft;
    }

    private Invoice(
        Guid id,
        string invoiceNumber,
        Guid customerId,
        DateTime issueDate,
        DateTime dueDate,
        InvoiceStatus status)
    {
        Id = id;
        InvoiceNumber = invoiceNumber;
        CustomerId = customerId;
        IssueDate = issueDate;
        DueDate = dueDate;
        Status = status;
        Customer = null!;
    }

    public Guid Id { get; }
    public string InvoiceNumber { get; }
    public Customer Customer { get; private set; }
    private Guid CustomerId { get; set; }
    public DateTime IssueDate { get; private set; }
    public DateTime DueDate { get; private set; }
    public InvoiceStatus Status { get; private set; }
    public IReadOnlyCollection<InvoiceItem> Items => _items.AsReadOnly();
    public decimal Total => _items.Sum(item => item.Subtotal);

    public void AddItem(InvoiceItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (Status != InvoiceStatus.Draft)
        {
            throw new InvalidOperationException("Items can only be changed while the invoice is in Draft status.");
        }

        _items.Add(item);
    }

    public bool RemoveItem(Guid itemId)
    {
        if (Status != InvoiceStatus.Draft)
        {
            throw new InvalidOperationException("Items can only be changed while the invoice is in Draft status.");
        }

        var item = _items.SingleOrDefault(existingItem => existingItem.Id == itemId);
        return item is not null && _items.Remove(item);
    }

    public void UpdateDates(DateTime issueDate, DateTime dueDate)
    {
        if (Status != InvoiceStatus.Draft)
        {
            throw new InvalidOperationException("Dates can only be changed while the invoice is in Draft status.");
        }

        if (dueDate < issueDate)
        {
            throw new ArgumentException("Due date cannot be earlier than issue date.", nameof(dueDate));
        }

        IssueDate = issueDate;
        DueDate = dueDate;
    }

    public void Send()
    {
        if (CustomerId == Guid.Empty)
        {
            throw new InvalidOperationException("A finalized invoice must reference a valid customer.");
        }

        if (_items.Count == 0)
        {
            throw new InvalidOperationException("A finalized invoice must contain at least one item.");
        }

        if (Status != InvoiceStatus.Draft)
        {
            throw new InvalidOperationException("Only a Draft invoice can be sent.");
        }

        Status = InvoiceStatus.Sent;
    }

    public void MarkPaid()
    {
        if (Status != InvoiceStatus.Sent && Status != InvoiceStatus.Overdue)
        {
            throw new InvalidOperationException("Only a Sent or Overdue invoice can be marked Paid.");
        }

        Status = InvoiceStatus.Paid;
    }

    public void MarkOverdue()
    {
        if (Status != InvoiceStatus.Sent)
        {
            throw new InvalidOperationException("Only a Sent invoice can be marked Overdue.");
        }

        Status = InvoiceStatus.Overdue;
    }
}
