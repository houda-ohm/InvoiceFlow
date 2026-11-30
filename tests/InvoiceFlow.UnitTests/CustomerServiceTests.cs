using InvoiceFlow.Application.Customers;
using InvoiceFlow.Application.Exceptions;
using InvoiceFlow.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace InvoiceFlow.UnitTests;

public sealed class CustomerServiceTests
{
    [Fact]
    public async Task CreateReturnsCreatedCustomer()
    {
        await using var context = CreateContext();
        var service = new CustomerService(context);

        var response = await service.CreateAsync(new CustomerRequest(
            "Contoso GmbH", "billing@contoso.de", "+49 123", "Berlin"));

        Assert.NotEqual(Guid.Empty, response.Id);
        Assert.Equal("Contoso GmbH", response.Name);
        Assert.Equal("billing@contoso.de", response.Email);
        Assert.Single(context.Customers);
    }

    [Fact]
    public async Task CreateRejectsMissingName()
    {
        await using var context = CreateContext();
        var service = new CustomerService(context);

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateAsync(new CustomerRequest("", "billing@example.com", null, null)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("not-an-email")]
    [InlineData("Customer <customer@example.com>")]
    public async Task CreateRejectsInvalidEmailWithoutPersistingCustomer(string? email)
    {
        await using var context = CreateContext();
        var service = new CustomerService(context);

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateAsync(new CustomerRequest("Customer", email!, null, null)));

        Assert.Empty(context.Customers);
    }

    [Fact]
    public async Task CreateRejectsEmailAlreadyUsedWithDifferentCasing()
    {
        await using var context = CreateContext();
        var service = new CustomerService(context);
        await service.CreateAsync(new CustomerRequest(
            "First Customer", "billing@example.com", null, null));

        var exception = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateAsync(new CustomerRequest(
                "Second Customer", "BILLING@EXAMPLE.COM", null, null)));

        Assert.Equal(ConflictException.DuplicateUniqueValueMessage, exception.Message);
        Assert.Single(context.Customers);
    }

    [Fact]
    public async Task UpdateChangesExistingCustomer()
    {
        await using var context = CreateContext();
        var service = new CustomerService(context);
        var created = await service.CreateAsync(new CustomerRequest(
            "Contoso", "billing@contoso.de", null, null));

        var updated = await service.UpdateAsync(created.Id, new CustomerRequest(
            "Contoso Updated", "  Accounts@Contoso.de  ", "123", "Munich"));

        Assert.Equal("Contoso Updated", updated.Name);
        Assert.Equal("Accounts@Contoso.de", updated.Email);
    }

    [Fact]
    public async Task UpdateRejectsInvalidEmailWithoutChangingCustomer()
    {
        await using var context = CreateContext();
        var service = new CustomerService(context);
        var created = await service.CreateAsync(new CustomerRequest(
            "Contoso", "billing@contoso.de", null, null));

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.UpdateAsync(created.Id, new CustomerRequest(
                "Contoso Updated", "not-an-email", null, null)));

        var unchanged = await context.Customers.SingleAsync(customer => customer.Id == created.Id);
        Assert.Equal("Contoso", unchanged.Name);
        Assert.Equal("billing@contoso.de", unchanged.Email);
    }

    [Fact]
    public async Task UpdateRejectsAnotherCustomersEmailWithDifferentCasing()
    {
        await using var context = CreateContext();
        var service = new CustomerService(context);
        await service.CreateAsync(new CustomerRequest(
            "First Customer", "first@example.com", null, null));
        var second = await service.CreateAsync(new CustomerRequest(
            "Second Customer", "second@example.com", null, null));

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.UpdateAsync(second.Id, new CustomerRequest(
                "Second Customer", "FIRST@EXAMPLE.COM", null, null)));

        var unchanged = await context.Customers.SingleAsync(customer => customer.Id == second.Id);
        Assert.Equal("second@example.com", unchanged.Email);
    }

    [Fact]
    public async Task UpdateAllowsCustomerToRetainOwnEmailWithDifferentCasing()
    {
        await using var context = CreateContext();
        var service = new CustomerService(context);
        var created = await service.CreateAsync(new CustomerRequest(
            "Customer", "billing@example.com", null, null));

        var updated = await service.UpdateAsync(created.Id, new CustomerRequest(
            "Customer", "BILLING@EXAMPLE.COM", null, null));

        Assert.Equal("BILLING@EXAMPLE.COM", updated.Email);
    }

    [Fact]
    public async Task GetAllReturnsFirstAndSecondPages()
    {
        await using var context = CreateContext();
        var service = new CustomerService(context);

        await service.CreateAsync(new CustomerRequest("Customer C", "c@example.com", null, null));
        await service.CreateAsync(new CustomerRequest("Customer A", "a@example.com", null, null));
        await service.CreateAsync(new CustomerRequest("Customer B", "b@example.com", null, null));

        var firstPage = await service.GetAllAsync(1, 2);
        var secondPage = await service.GetAllAsync(2, 2);

        Assert.Equal(3, firstPage.TotalCount);
        Assert.Equal(2, firstPage.Items.Count);
        Assert.Single(secondPage.Items);
        Assert.Equal("Customer C", secondPage.Items.First().Name);
    }

    [Fact]
    public async Task GetAllReturnsEmptyPageAndValidTotalCount()
    {
        await using var context = CreateContext();
        var service = new CustomerService(context);

        var emptyPage = await service.GetAllAsync(3, 10);

        Assert.Empty(emptyPage.Items);
        Assert.Equal(0, emptyPage.TotalCount);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task GetAllRejectsInvalidPagination(int pageNumber, int pageSize)
    {
        await using var context = CreateContext();
        var service = new CustomerService(context);

        await Assert.ThrowsAsync<ValidationException>(() =>
            service.GetAllAsync(pageNumber, pageSize));
    }

    [Fact]
    public async Task DeleteCustomerWithoutInvoicesSucceeds()
    {
        await using var context = CreateContext();
        var service = new CustomerService(context);
        var customer = await service.CreateAsync(new CustomerRequest(
            "Delete Me", "delete@example.com", null, null));

        await service.DeleteAsync(customer.Id);

        Assert.False(await context.Customers.AnyAsync(existing => existing.Id == customer.Id));
    }

    [Fact]
    public async Task DeleteCustomerWithInvoicesReturnsConflict()
    {
        await using var context = CreateContext();
        var customerService = new CustomerService(context);
        var customer = await customerService.CreateAsync(new CustomerRequest(
            "Linked Customer", "linked@example.com", null, null));
        var domainCustomer = await context.Customers.SingleAsync(existing => existing.Id == customer.Id);
        context.Invoices.Add(new InvoiceFlow.Domain.Entities.Invoice(
            "INV-LINKED", domainCustomer, new DateTime(2026, 1, 1), new DateTime(2026, 1, 31)));
        await context.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            customerService.DeleteAsync(customer.Id));
    }

    [Fact]
    public async Task DeleteUnknownCustomerReturnsNotFound()
    {
        await using var context = CreateContext();
        var service = new CustomerService(context);

        await Assert.ThrowsAsync<NotFoundException>(() => service.DeleteAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetByIdReturnsNotFoundForUnknownCustomer()
    {
        await using var context = CreateContext();
        var service = new CustomerService(context);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.GetByIdAsync(Guid.NewGuid()));
    }

    private static InvoiceDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<InvoiceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new InvoiceDbContext(options);
    }
}
