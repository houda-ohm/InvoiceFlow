using InvoiceFlow.Domain.Entities;
using InvoiceFlow.Domain.Enums;

namespace InvoiceFlow.UnitTests;

public sealed class InvoiceTests
{
    [Fact]
    public void ItemSubtotalUsesQuantityAndUnitPrice()
    {
        var item = new InvoiceItem("Consulting", 2.5m, 80m);

        Assert.Equal(200m, item.Subtotal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ItemRejectsInvalidQuantity(decimal quantity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new InvoiceItem("Consulting", quantity, 80m));
    }

    [Fact]
    public void ItemRejectsNegativeUnitPrice()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new InvoiceItem("Consulting", 1m, -0.01m));
    }

    [Fact]
    public void InvoiceTotalSumsItemSubtotals()
    {
        var invoice = CreateDraftInvoice();
        invoice.AddItem(new InvoiceItem("Consulting", 2m, 100m));
        invoice.AddItem(new InvoiceItem("License", 3m, 25m));

        Assert.Equal(275m, invoice.Total);
    }

    [Fact]
    public void SendRejectsInvoiceWithoutItems()
    {
        var invoice = CreateDraftInvoice();

        Assert.Throws<InvalidOperationException>(() => invoice.Send());
    }

    [Fact]
    public void SendChangesDraftInvoiceToSent()
    {
        var invoice = CreateDraftInvoice();
        invoice.AddItem(new InvoiceItem("Consulting", 1m, 100m));

        invoice.Send();

        Assert.Equal(InvoiceStatus.Sent, invoice.Status);
    }

    [Fact]
    public void SentInvoiceCanBeMarkedPaid()
    {
        var invoice = CreateDraftInvoice();
        invoice.AddItem(new InvoiceItem("Consulting", 1m, 100m));
        invoice.Send();

        invoice.MarkPaid();

        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
    }

    [Fact]
    public void SentInvoiceCanBeMarkedOverdue()
    {
        var invoice = CreateDraftInvoice();
        invoice.AddItem(new InvoiceItem("Consulting", 1m, 100m));
        invoice.Send();

        invoice.MarkOverdue();

        Assert.Equal(InvoiceStatus.Overdue, invoice.Status);
    }

    [Fact]
    public void ItemsCannotBeChangedAfterSending()
    {
        var invoice = CreateDraftInvoice();
        var item = new InvoiceItem("Consulting", 1m, 100m);
        invoice.AddItem(item);
        invoice.Send();

        Assert.Throws<InvalidOperationException>(() =>
            invoice.RemoveItem(item.Id));
    }

    private static Invoice CreateDraftInvoice()
    {
        var customer = new Customer("Example Customer", "customer@example.com");
        var issueDate = new DateTime(2026, 1, 1);

        return new Invoice("INV-2026-001", customer, issueDate, issueDate.AddDays(30));
    }
}
