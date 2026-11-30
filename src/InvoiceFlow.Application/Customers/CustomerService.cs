using InvoiceFlow.Application.Data;
using InvoiceFlow.Application.Exceptions;
using InvoiceFlow.Application.Pagination;
using InvoiceFlow.Domain.Entities;
using InvoiceFlow.Domain.Validation;
using Microsoft.EntityFrameworkCore;

namespace InvoiceFlow.Application.Customers;

public sealed class CustomerService(IInvoiceFlowDbContext context) : ICustomerService
{
    public async Task<CustomerResponse> CreateAsync(CustomerRequest request, CancellationToken cancellationToken = default)
    {
        Validate(request);
        await EnsureEmailIsAvailableAsync(request.Email, null, cancellationToken);

        var customer = new Customer(request.Name, request.Email, request.Phone, request.Address);
        context.Customers.Add(customer);
        await context.SaveChangesAsync(cancellationToken);

        return Map(customer);
    }

    public async Task<CustomerResponse> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            throw new ValidationException("Customer ID is required.");
        }

        var customer = await context.Customers
            .AsNoTracking()
            .SingleOrDefaultAsync(customer => customer.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Customer '{id}' was not found.");

        return Map(customer);
    }

    public async Task<PagedResult<CustomerResponse>> GetAllAsync(
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        PaginationValidator.Validate(pageNumber, pageSize);

        var query = context.Customers
            .AsNoTracking()
            .OrderBy(customer => customer.Name);

        var totalCount = await query.CountAsync(cancellationToken);
        var customers = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(customer => new CustomerResponse(
                customer.Id,
                customer.Name,
                customer.Email,
                customer.Phone,
                customer.Address))
            .ToListAsync(cancellationToken);

        return new PagedResult<CustomerResponse>(
            customers,
            pageNumber,
            pageSize,
            totalCount);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            throw new ValidationException("Customer ID is required.");
        }

        var customer = await context.Customers
            .SingleOrDefaultAsync(customer => customer.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Customer '{id}' was not found.");

        var hasInvoices = await context.Invoices
            .AnyAsync(invoice => EF.Property<Guid>(invoice, "CustomerId") == id, cancellationToken);

        if (hasInvoices)
        {
            throw new InvalidOperationException("A customer with invoices cannot be deleted.");
        }

        context.Customers.Remove(customer);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<CustomerResponse> UpdateAsync(Guid id, CustomerRequest request, CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            throw new ValidationException("Customer ID is required.");
        }

        Validate(request);

        var customer = await context.Customers
            .SingleOrDefaultAsync(customer => customer.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Customer '{id}' was not found.");

        await EnsureEmailIsAvailableAsync(request.Email, customer.Id, cancellationToken);
        customer.UpdateDetails(request.Name, request.Email, request.Phone, request.Address);
        await context.SaveChangesAsync(cancellationToken);

        return Map(customer);
    }

    private static void Validate(CustomerRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new ValidationException("Customer name is required.");
        }

        if (!CustomerEmailValidator.IsValid(request.Email))
        {
            throw new ValidationException(CustomerEmailValidator.ErrorMessage);
        }

        if (request.Name.Trim().Length > 200)
        {
            throw new ValidationException("Customer name cannot exceed 200 characters.");
        }

    }

    private async Task EnsureEmailIsAvailableAsync(
        string email,
        Guid? excludedCustomerId,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = email.Trim().ToUpperInvariant();
        var matchingCustomers = context.Customers
            .Where(customer => customer.Email.ToUpper() == normalizedEmail);

        if (excludedCustomerId.HasValue)
        {
            matchingCustomers = matchingCustomers
                .Where(customer => customer.Id != excludedCustomerId.Value);
        }

        if (await matchingCustomers.AnyAsync(cancellationToken))
        {
            throw new ConflictException(ConflictException.DuplicateUniqueValueMessage);
        }
    }

    private static CustomerResponse Map(Customer customer) =>
        new(customer.Id, customer.Name, customer.Email, customer.Phone, customer.Address);
}
