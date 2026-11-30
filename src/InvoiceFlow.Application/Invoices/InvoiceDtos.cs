using InvoiceFlow.Domain.Enums;

namespace InvoiceFlow.Application.Invoices;

public sealed record CreateInvoiceRequest(
    Guid CustomerId,
    string InvoiceNumber,
    DateTime IssueDate,
    DateTime DueDate,
    IReadOnlyCollection<InvoiceItemRequest>? Items);

public sealed record UpdateInvoiceRequest(
    DateTime IssueDate,
    DateTime DueDate);

public sealed record InvoiceItemRequest(
    string Description,
    decimal Quantity,
    decimal UnitPrice);

public sealed record InvoiceItemResponse(
    Guid Id,
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal Subtotal);

public sealed record InvoiceResponse(
    Guid Id,
    string InvoiceNumber,
    Guid CustomerId,
    DateTime IssueDate,
    DateTime DueDate,
    InvoiceStatus Status,
    decimal Total,
    IReadOnlyCollection<InvoiceItemResponse> Items);

public sealed record InvoiceListResponse(
    Guid Id,
    string InvoiceNumber,
    Guid CustomerId,
    string CustomerName,
    DateTime IssueDate,
    DateTime DueDate,
    InvoiceStatus Status,
    decimal Subtotal,
    decimal Total);
