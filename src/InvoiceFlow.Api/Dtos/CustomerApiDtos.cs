using System.ComponentModel.DataAnnotations;
using InvoiceFlow.Api.Attributes;
using InvoiceFlow.Domain.Validation;

namespace InvoiceFlow.Api.Dtos;

public sealed record CreateCustomerRequest
{
    [Required]
    [MaxLength(200)]
    public string Name { get; init; } = string.Empty;

    [Required(ErrorMessage = CustomerEmailValidator.ErrorMessage)]
    [CustomerEmailAddress]
    public string Email { get; init; } = string.Empty;

    [MaxLength(50)]
    public string? Phone { get; init; }

    [MaxLength(500)]
    public string? Address { get; init; }
}

public sealed record UpdateCustomerRequest
{
    [Required]
    [MaxLength(200)]
    public string Name { get; init; } = string.Empty;

    [Required(ErrorMessage = CustomerEmailValidator.ErrorMessage)]
    [CustomerEmailAddress]
    public string Email { get; init; } = string.Empty;

    [MaxLength(50)]
    public string? Phone { get; init; }

    [MaxLength(500)]
    public string? Address { get; init; }
}
