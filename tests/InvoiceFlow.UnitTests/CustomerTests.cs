using InvoiceFlow.Domain.Entities;

namespace InvoiceFlow.UnitTests;

public sealed class CustomerTests
{
    [Fact]
    public void ConstructorRejectsEmptyName()
    {
        Assert.Throws<ArgumentException>(() =>
            new Customer("", "customer@example.com"));
    }

    [Fact]
    public void ConstructorRejectsEmptyEmail()
    {
        Assert.Throws<ArgumentException>(() =>
            new Customer("Customer", ""));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("not-an-email")]
    [InlineData("Customer <customer@example.com>")]
    public void ConstructorRejectsInvalidEmail(string? email)
    {
        Assert.Throws<ArgumentException>(() =>
            new Customer("Customer", email!));
    }

    [Fact]
    public void ConstructorTrimsEmailAndPreservesCasing()
    {
        var customer = new Customer("Customer", "  Billing@Example.com  ");

        Assert.Equal("Billing@Example.com", customer.Email);
    }

    [Fact]
    public void UpdateRejectsInvalidEmailWithoutChangingCustomer()
    {
        var customer = new Customer("Customer", "billing@example.com");

        Assert.Throws<ArgumentException>(() =>
            customer.UpdateDetails("Updated", "not-an-email"));

        Assert.Equal("Customer", customer.Name);
        Assert.Equal("billing@example.com", customer.Email);
    }

    [Fact]
    public void UpdateTrimsEmailAndPreservesCasing()
    {
        var customer = new Customer("Customer", "billing@example.com");

        customer.UpdateDetails("Updated", "  Accounts@Example.com  ");

        Assert.Equal("Accounts@Example.com", customer.Email);
    }

    [Fact]
    public void ConstructorRejectsEmptyId()
    {
        Assert.Throws<ArgumentException>(() =>
            new Customer(Guid.Empty, "Customer", "customer@example.com"));
    }
}
