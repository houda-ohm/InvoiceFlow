using System.ComponentModel.DataAnnotations;

namespace InvoiceFlow.Api.Dtos;

public sealed record UpdateInvoiceApiRequest
{
    [Required]
    public DateTime? IssueDate { get; init; }

    [Required]
    public DateTime? DueDate { get; init; }
}

public sealed record CreateInvoiceApiRequest
{
    [Required]
    public Guid? CustomerId { get; init; }

    [Required]
    [MaxLength(50)]
    public string InvoiceNumber { get; init; } = string.Empty;

    [Required]
    public DateTime? IssueDate { get; init; }

    [Required]
    public DateTime? DueDate { get; init; }

    public IReadOnlyCollection<CreateInvoiceItemApiRequest>? Items { get; init; }
}

public sealed record CreateInvoiceItemApiRequest
{
    [Required]
    [MaxLength(500)]
    public string Description { get; init; } = string.Empty;

    public decimal Quantity { get; init; }

    public decimal UnitPrice { get; init; }
}
