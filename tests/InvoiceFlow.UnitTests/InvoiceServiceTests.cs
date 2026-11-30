using InvoiceFlow.Application.Exceptions;
using InvoiceFlow.Application.Invoices;
using InvoiceFlow.Domain.Enums;
using InvoiceFlow.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace InvoiceFlow.UnitTests;

public sealed class InvoiceServiceTests
{
    [Fact]
    public async Task CreateAddsItemsAndCalculatesTotal()
    {
        await using var context = CreateContext();
        var customer = await CreateCustomerAsync(context);
        var service = new InvoiceService(context);

        var invoice = await service.CreateAsync(new CreateInvoiceRequest(
            customer.Id,
            "INV-001",
            new DateTime(2026, 1, 1),
            new DateTime(2026, 1, 31),
            [
                new InvoiceItemRequest("Consulting", 2m, 100m),
                new InvoiceItemRequest("License", 1m, 75m)
            ]));

        Assert.Equal(275m, invoice.Total);
        Assert.Equal(2, invoice.Items.Count);
        Assert.Equal(InvoiceStatus.Draft, invoice.Status);
    }

    [Fact]
    public async Task CreateRejectsUnknownCustomer()
    {
        await using var context = CreateContext();
        var service = new InvoiceService(context);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.CreateAsync(new CreateInvoiceRequest(
                Guid.NewGuid(),
                "INV-001",
                new DateTime(2026, 1, 1),
                new DateTime(2026, 1, 31),
                null)));
    }

    [Fact]
    public async Task SendRequiresAtLeastOneItem()
    {
        await using var context = CreateContext();
        var customer = await CreateCustomerAsync(context);
        var service = new InvoiceService(context);
        var invoice = await service.CreateAsync(new CreateInvoiceRequest(
            customer.Id,
            "INV-002",
            new DateTime(2026, 1, 1),
            new DateTime(2026, 1, 31),
            null));

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SendAsync(invoice.Id));
    }

    [Fact]
    public async Task SendThenMarkPaidChangesStatus()
    {
        await using var context = CreateContext();
        var customer = await CreateCustomerAsync(context);
        var service = new InvoiceService(context);
        var invoice = await service.CreateAsync(new CreateInvoiceRequest(
            customer.Id,
            "INV-003",
            new DateTime(2026, 1, 1),
            new DateTime(2026, 1, 31),
            [new InvoiceItemRequest("Service", 1m, 150m)]));

        var sent = await service.SendAsync(invoice.Id);
        var paid = await service.MarkAsPaidAsync(invoice.Id);

        Assert.Equal(InvoiceStatus.Sent, sent.Status);
        Assert.Equal(InvoiceStatus.Paid, paid.Status);
    }

    [Fact]
    public async Task GetAllReturnsPagedProjectedInvoices()
    {
        await using var context = CreateContext();
        var customer = await CreateCustomerAsync(context);
        var service = new InvoiceService(context);

        await service.CreateAsync(new CreateInvoiceRequest(
            customer.Id, "INV-A", new DateTime(2026, 1, 1), new DateTime(2026, 1, 31),
            [new InvoiceItemRequest("A", 1m, 10m)]));
        await service.CreateAsync(new CreateInvoiceRequest(
            customer.Id, "INV-B", new DateTime(2026, 1, 2), new DateTime(2026, 2, 1),
            [new InvoiceItemRequest("B", 2m, 20m)]));
        await service.CreateAsync(new CreateInvoiceRequest(
            customer.Id, "INV-C", new DateTime(2026, 1, 3), new DateTime(2026, 2, 2),
            [new InvoiceItemRequest("C", 3m, 30m)]));

        var firstPage = await service.GetAllAsync(1, 2);
        var secondPage = await service.GetAllAsync(2, 2);

        Assert.Equal(3, firstPage.TotalCount);
        Assert.Equal(2, firstPage.Items.Count);
        Assert.Single(secondPage.Items);
        Assert.Equal("INV-A", secondPage.Items.First().InvoiceNumber);
        Assert.Equal(customer.Id, secondPage.Items.First().CustomerId);
        Assert.Equal(customer.Name, secondPage.Items.First().CustomerName);
        Assert.Equal(new DateTime(2026, 1, 1), secondPage.Items.First().IssueDate);
        Assert.Equal(new DateTime(2026, 1, 31), secondPage.Items.First().DueDate);
        Assert.Equal(InvoiceStatus.Draft, secondPage.Items.First().Status);
        Assert.Equal(10m, secondPage.Items.First().Subtotal);
        Assert.Equal(10m, secondPage.Items.First().Total);
    }

    [Fact]
    public async Task GetAllReturnsEmptyInvoicePage()
    {
        await using var context = CreateContext();
        var service = new InvoiceService(context);

        var emptyPage = await service.GetAllAsync(1, 20);

        Assert.Empty(emptyPage.Items);
        Assert.Equal(0, emptyPage.TotalCount);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task GetAllRejectsInvalidInvoicePagination(int pageNumber, int pageSize)
    {
        await using var context = CreateContext();
        var service = new InvoiceService(context);

        await Assert.ThrowsAsync<Application.Exceptions.ValidationException>(() =>
            service.GetAllAsync(pageNumber, pageSize));
    }

    [Fact]
    public async Task UpdateDraftInvoiceChangesDates()
    {
        await using var context = CreateContext();
        var customer = await CreateCustomerAsync(context);
        var service = new InvoiceService(context);
        var invoice = await service.CreateAsync(new CreateInvoiceRequest(
            customer.Id, "INV-UPDATE", new DateTime(2026, 1, 1), new DateTime(2026, 1, 31), null));

        var updated = await service.UpdateAsync(invoice.Id, new UpdateInvoiceRequest(
            new DateTime(2026, 2, 1), new DateTime(2026, 2, 28)));

        Assert.Equal(new DateTime(2026, 2, 1), updated.IssueDate);
        Assert.Equal(new DateTime(2026, 2, 28), updated.DueDate);
    }

    [Fact]
    public async Task UpdateRejectsUnknownInvoice()
    {
        await using var context = CreateContext();
        var service = new InvoiceService(context);

        await Assert.ThrowsAsync<NotFoundException>(() => service.UpdateAsync(
            Guid.NewGuid(),
            new UpdateInvoiceRequest(new DateTime(2026, 1, 1), new DateTime(2026, 1, 31))));
    }

    [Fact]
    public async Task UpdateRejectsNonDraftInvoice()
    {
        await using var context = CreateContext();
        var customer = await CreateCustomerAsync(context);
        var service = new InvoiceService(context);
        var invoice = await service.CreateAsync(new CreateInvoiceRequest(
            customer.Id, "INV-SENT", new DateTime(2026, 1, 1), new DateTime(2026, 1, 31),
            [new InvoiceItemRequest("Service", 1m, 10m)]));
        await service.SendAsync(invoice.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateAsync(
            invoice.Id,
            new UpdateInvoiceRequest(new DateTime(2026, 2, 1), new DateTime(2026, 2, 28))));
    }

    [Fact]
    public async Task DeleteDraftInvoiceDeletesItems()
    {
        await using var context = CreateContext();
        var customer = await CreateCustomerAsync(context);
        var service = new InvoiceService(context);
        var invoice = await service.CreateAsync(new CreateInvoiceRequest(
            customer.Id, "INV-DELETE", new DateTime(2026, 1, 1), new DateTime(2026, 1, 31),
            [new InvoiceItemRequest("Service", 1m, 10m)]));

        await service.DeleteAsync(invoice.Id);

        Assert.False(await context.Invoices.AnyAsync(existing => existing.Id == invoice.Id));
        Assert.Empty(context.InvoiceItems);
    }

    [Fact]
    public async Task DeleteRejectsNonDraftInvoice()
    {
        await using var context = CreateContext();
        var customer = await CreateCustomerAsync(context);
        var service = new InvoiceService(context);
        var invoice = await service.CreateAsync(new CreateInvoiceRequest(
            customer.Id, "INV-NODELETE", new DateTime(2026, 1, 1), new DateTime(2026, 1, 31),
            [new InvoiceItemRequest("Service", 1m, 10m)]));
        await service.SendAsync(invoice.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteAsync(invoice.Id));
    }

    [Fact]
    public async Task DeleteUnknownInvoiceReturnsNotFound()
    {
        await using var context = CreateContext();
        var service = new InvoiceService(context);

        await Assert.ThrowsAsync<NotFoundException>(() => service.DeleteAsync(Guid.NewGuid()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task MarkOverdueRejectsCurrentOrFutureDueDate(int dueOffset)
    {
        await using var context = CreateContext();
        var customer = await CreateCustomerAsync(context);
        var timeProvider = new FixedTimeProvider(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));
        var service = new InvoiceService(context, timeProvider);
        var dueDate = new DateTime(2026, 6, 15).AddDays(dueOffset);
        var invoice = await service.CreateAsync(new CreateInvoiceRequest(
            customer.Id, $"INV-DUE-{dueOffset}", new DateTime(2026, 6, 1), dueDate,
            [new InvoiceItemRequest("Service", 1m, 10m)]));
        await service.SendAsync(invoice.Id);

        await Assert.ThrowsAsync<ValidationException>(() => service.MarkAsOverdueAsync(invoice.Id));
    }

    [Fact]
    public async Task MarkOverdueAcceptsPastDueDate()
    {
        await using var context = CreateContext();
        var customer = await CreateCustomerAsync(context);
        var timeProvider = new FixedTimeProvider(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));
        var service = new InvoiceService(context, timeProvider);
        var invoice = await service.CreateAsync(new CreateInvoiceRequest(
            customer.Id, "INV-OVERDUE", new DateTime(2026, 5, 1), new DateTime(2026, 6, 14),
            [new InvoiceItemRequest("Service", 1m, 10m)]));
        await service.SendAsync(invoice.Id);

        var overdue = await service.MarkAsOverdueAsync(invoice.Id);

        Assert.Equal(InvoiceStatus.Overdue, overdue.Status);
    }

    [Fact]
    public async Task MarkOverdueRejectsNonSentInvoice()
    {
        await using var context = CreateContext();
        var customer = await CreateCustomerAsync(context);
        var timeProvider = new FixedTimeProvider(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));
        var service = new InvoiceService(context, timeProvider);
        var invoice = await service.CreateAsync(new CreateInvoiceRequest(
            customer.Id, "INV-DRAFT", new DateTime(2026, 5, 1), new DateTime(2026, 6, 14),
            [new InvoiceItemRequest("Service", 1m, 10m)]));

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.MarkAsOverdueAsync(invoice.Id));
    }

    [Fact]
    public async Task MarkOverdueUnknownInvoiceReturnsNotFound()
    {
        await using var context = CreateContext();
        var timeProvider = new FixedTimeProvider(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));
        var service = new InvoiceService(context, timeProvider);

        await Assert.ThrowsAsync<NotFoundException>(() => service.MarkAsOverdueAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task AddItemRecalculatesInvoiceTotal()
    {
        await using var context = CreateContext();
        var customer = await CreateCustomerAsync(context);
        var service = new InvoiceService(context);
        var invoice = await service.CreateAsync(new CreateInvoiceRequest(
            customer.Id,
            "INV-004",
            new DateTime(2026, 1, 1),
            new DateTime(2026, 1, 31),
            null));

        var updated = await service.AddItemAsync(
            invoice.Id,
            new InvoiceItemRequest("Support", 3m, 40m));

        Assert.Equal(120m, updated.Total);
        Assert.Single(updated.Items);
    }

    private static async Task<InvoiceFlow.Domain.Entities.Customer> CreateCustomerAsync(InvoiceDbContext context)
    {
        var customer = new InvoiceFlow.Domain.Entities.Customer(
            "Test Customer", "test@example.com");
        context.Customers.Add(customer);
        await context.SaveChangesAsync();
        return customer;
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private static InvoiceDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<InvoiceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new InvoiceDbContext(options);
    }
}
