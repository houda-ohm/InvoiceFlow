namespace InvoiceFlow.Application.Customers;

public sealed record CustomerRequest(
    string Name,
    string Email,
    string? Phone,
    string? Address);

public sealed record CustomerResponse(
    Guid Id,
    string Name,
    string Email,
    string? Phone,
    string? Address);
