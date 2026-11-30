using InvoiceFlow.Application.Data;
using InvoiceFlow.Application.Exceptions;
using InvoiceFlow.Application.Pagination;
using InvoiceFlow.Domain.Entities;
using InvoiceFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace InvoiceFlow.Application.Invoices;

public sealed class InvoiceService : IInvoiceService
{
    private readonly IInvoiceFlowDbContext _context;
    private readonly TimeProvider _timeProvider;

    public InvoiceService(IInvoiceFlowDbContext context)
        : this(context, TimeProvider.System)
    {
    }

    public InvoiceService(IInvoiceFlowDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<InvoiceResponse> CreateAsync(CreateInvoiceRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.CustomerId == Guid.Empty)
        {
            throw new ValidationException("Customer ID is required.");
        }

        if (string.IsNullOrWhiteSpace(request.InvoiceNumber))
        {
            throw new ValidationException("Invoice number is required.");
        }

        if (request.InvoiceNumber.Trim().Length > 50)
        {
            throw new ValidationException("Invoice number cannot exceed 50 characters.");
        }

        if (request.DueDate < request.IssueDate)
        {
            throw new ValidationException("Due date cannot be earlier than issue date.");
        }

        var customer = await _context.Customers
            .SingleOrDefaultAsync(customer => customer.Id == request.CustomerId, cancellationToken)
            ?? throw new NotFoundException($"Customer '{request.CustomerId}' was not found.");

        if (await _context.Invoices.AnyAsync(invoice => invoice.InvoiceNumber == request.InvoiceNumber.Trim(), cancellationToken))
        {
            throw new ValidationException($"Invoice number '{request.InvoiceNumber.Trim()}' already exists.");
        }

        var invoice = new Invoice(request.InvoiceNumber, customer, request.IssueDate, request.DueDate);

        if (request.Items is not null)
        {
            foreach (var itemRequest in request.Items)
            {
                var item = CreateItem(itemRequest);
                invoice.AddItem(item);
            }
        }

        _context.Invoices.Add(invoice);
        await _context.SaveChangesAsync(cancellationToken);

        return Map(invoice);
    }

    public async Task<InvoiceResponse> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var invoice = await GetTrackedOrQueryAsync(id, asNoTracking: true, cancellationToken);
        return Map(invoice);
    }

    public async Task<PagedResult<InvoiceListResponse>> GetAllAsync(
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        PaginationValidator.Validate(pageNumber, pageSize);

        var query = _context.Invoices
            .AsNoTracking()
            .OrderByDescending(invoice => invoice.IssueDate)
            .ThenBy(invoice => invoice.Id);

        var totalCount = await query.CountAsync(cancellationToken);
        var invoices = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(invoice => new InvoiceListResponse(
                invoice.Id,
                invoice.InvoiceNumber,
                invoice.Customer.Id,
                invoice.Customer.Name,
                invoice.IssueDate,
                invoice.DueDate,
                invoice.Status,
                invoice.Items.Sum(item => item.Quantity * item.UnitPrice),
                invoice.Items.Sum(item => item.Quantity * item.UnitPrice)))
            .ToListAsync(cancellationToken);

        return new PagedResult<InvoiceListResponse>(
            invoices,
            pageNumber,
            pageSize,
            totalCount);
    }

    public async Task<InvoiceResponse> AddItemAsync(Guid invoiceId, InvoiceItemRequest request, CancellationToken cancellationToken = default)
    {
        var invoice = await GetTrackedOrQueryAsync(invoiceId, asNoTracking: false, cancellationToken);
        invoice.AddItem(CreateItem(request));
        await _context.SaveChangesAsync(cancellationToken);

        return Map(invoice);
    }

    public async Task<InvoiceResponse> UpdateAsync(
        Guid invoiceId,
        UpdateInvoiceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var invoice = await GetTrackedOrQueryAsync(invoiceId, asNoTracking: false, cancellationToken);
        invoice.UpdateDates(request.IssueDate, request.DueDate);
        await _context.SaveChangesAsync(cancellationToken);

        return Map(invoice);
    }

    public async Task DeleteAsync(Guid invoiceId, CancellationToken cancellationToken = default)
    {
        var invoice = await GetTrackedOrQueryAsync(invoiceId, asNoTracking: false, cancellationToken);

        if (invoice.Status != InvoiceStatus.Draft)
        {
            throw new InvalidOperationException("Only Draft invoices can be deleted.");
        }

        _context.Invoices.Remove(invoice);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<InvoiceResponse> SendAsync(Guid invoiceId, CancellationToken cancellationToken = default)
    {
        var invoice = await GetTrackedOrQueryAsync(invoiceId, asNoTracking: false, cancellationToken);
        invoice.Send();
        await _context.SaveChangesAsync(cancellationToken);

        return Map(invoice);
    }

    public async Task<InvoiceResponse> MarkAsPaidAsync(Guid invoiceId, CancellationToken cancellationToken = default)
    {
        var invoice = await GetTrackedOrQueryAsync(invoiceId, asNoTracking: false, cancellationToken);
        invoice.MarkPaid();
        await _context.SaveChangesAsync(cancellationToken);

        return Map(invoice);
    }

    public async Task<InvoiceResponse> MarkAsOverdueAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default)
    {
        var invoice = await GetTrackedOrQueryAsync(invoiceId, asNoTracking: false, cancellationToken);

        if (invoice.Status != InvoiceStatus.Sent)
        {
            throw new InvalidOperationException("Only Sent invoices can be marked Overdue.");
        }

        var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var dueDate = DateOnly.FromDateTime(invoice.DueDate);

        if (dueDate >= today)
        {
            throw new ValidationException("Only invoices with a past due date can be marked Overdue.");
        }

        invoice.MarkOverdue();
        await _context.SaveChangesAsync(cancellationToken);

        return Map(invoice);
    }

    private async Task<Invoice> GetTrackedOrQueryAsync(Guid id, bool asNoTracking, CancellationToken cancellationToken)
    {
        if (id == Guid.Empty)
        {
            throw new ValidationException("Invoice ID is required.");
        }

        var query = _context.Invoices
            .Include(invoice => invoice.Customer)
            .Include(invoice => invoice.Items)
            .Where(invoice => invoice.Id == id);

        if (asNoTracking)
        {
            query = query.AsNoTracking();
        }

        return await query.SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException($"Invoice '{id}' was not found.");
    }

    private static InvoiceItem CreateItem(InvoiceItemRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Description))
        {
            throw new ValidationException("Invoice item description is required.");
        }

        if (request.Description.Trim().Length > 500)
        {
            throw new ValidationException("Invoice item description cannot exceed 500 characters.");
        }

        if (request.Quantity <= 0)
        {
            throw new ValidationException("Invoice item quantity must be greater than zero.");
        }

        if (request.UnitPrice < 0)
        {
            throw new ValidationException("Invoice item unit price cannot be negative.");
        }

        return new InvoiceItem(request.Description, request.Quantity, request.UnitPrice);
    }

    private static InvoiceResponse Map(Invoice invoice) =>
        new(
            invoice.Id,
            invoice.InvoiceNumber,
            invoice.Customer.Id,
            invoice.IssueDate,
            invoice.DueDate,
            invoice.Status,
            invoice.Total,
            invoice.Items
                .Select(item => new InvoiceItemResponse(
                    item.Id,
                    item.Description,
                    item.Quantity,
                    item.UnitPrice,
                    item.Subtotal))
                .ToList());
}
