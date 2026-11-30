using InvoiceFlow.Application.Pagination;

namespace InvoiceFlow.Application.Invoices;

public interface IInvoiceService
{
    Task<InvoiceResponse> CreateAsync(CreateInvoiceRequest request, CancellationToken cancellationToken = default);
    Task<InvoiceResponse> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PagedResult<InvoiceListResponse>> GetAllAsync(
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<InvoiceResponse> AddItemAsync(Guid invoiceId, InvoiceItemRequest request, CancellationToken cancellationToken = default);
    Task<InvoiceResponse> UpdateAsync(Guid invoiceId, UpdateInvoiceRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid invoiceId, CancellationToken cancellationToken = default);
    Task<InvoiceResponse> SendAsync(Guid invoiceId, CancellationToken cancellationToken = default);
    Task<InvoiceResponse> MarkAsPaidAsync(Guid invoiceId, CancellationToken cancellationToken = default);
    Task<InvoiceResponse> MarkAsOverdueAsync(Guid invoiceId, CancellationToken cancellationToken = default);
}
