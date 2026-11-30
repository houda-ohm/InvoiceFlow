using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace InvoiceFlow.ApiTests;

public sealed class CustomersEndpointsTests
{
    [Fact]
    public async Task CreateCustomerReturnsCreated()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/customers", new
        {
            name = "Contoso GmbH",
            email = "  Billing@Contoso.de  ",
            phone = "+49 123",
            address = "Berlin"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var customer = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Billing@Contoso.de", customer.GetProperty("email").GetString());
    }

    [Fact]
    public async Task CreateCustomerWithMissingNameReturnsValidationProblem()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/customers", new
        {
            name = "",
            email = "billing@contoso.de"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("not-an-email")]
    [InlineData("Customer <customer@example.com>")]
    public async Task CreateCustomerRejectsInvalidEmail(string? email)
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/customers", new
        {
            name = "Invalid Email Customer",
            email
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Customer email must be a valid email address.",
            await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CreateCustomerWithCaseInsensitiveDuplicateEmailReturnsConflict()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var firstResponse = await client.PostAsJsonAsync("/api/customers", new
        {
            name = "First Customer",
            email = "billing@example.com"
        });
        firstResponse.EnsureSuccessStatusCode();

        var duplicateResponse = await client.PostAsJsonAsync("/api/customers", new
        {
            name = "Second Customer",
            email = "BILLING@EXAMPLE.COM"
        });

        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
        Assert.Equal("application/problem+json", duplicateResponse.Content.Headers.ContentType?.MediaType);
        var problem = await duplicateResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Resource conflict", problem.GetProperty("title").GetString());
        Assert.Equal("A record with these unique values already exists.", problem.GetProperty("detail").GetString());
        Assert.DoesNotContain("BILLING@EXAMPLE.COM", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task UpdateCustomerWithAnotherCustomersEmailReturnsConflict()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var firstResponse = await client.PostAsJsonAsync("/api/customers", new
        {
            name = "First Customer",
            email = "first@example.com"
        });
        firstResponse.EnsureSuccessStatusCode();

        var secondResponse = await client.PostAsJsonAsync("/api/customers", new
        {
            name = "Second Customer",
            email = "second@example.com"
        });
        secondResponse.EnsureSuccessStatusCode();
        var second = await secondResponse.Content.ReadFromJsonAsync<JsonElement>();
        var secondId = second.GetProperty("id").GetGuid();

        var updateResponse = await client.PutAsJsonAsync($"/api/customers/{secondId}", new
        {
            name = "Second Customer",
            email = "FIRST@EXAMPLE.COM"
        });

        Assert.Equal(HttpStatusCode.Conflict, updateResponse.StatusCode);
        Assert.Contains("A record with these unique values already exists.",
            await updateResponse.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        var getResponse = await client.GetAsync($"/api/customers/{secondId}");
        getResponse.EnsureSuccessStatusCode();
        var unchanged = await getResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("second@example.com", unchanged.GetProperty("email").GetString());
    }

    [Fact]
    public async Task UpdateCustomerCanRetainItsOwnEmailWithDifferentCasing()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var createResponse = await client.PostAsJsonAsync("/api/customers", new
        {
            name = "Customer",
            email = "billing@example.com"
        });
        createResponse.EnsureSuccessStatusCode();
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var customerId = created.GetProperty("id").GetGuid();

        var updateResponse = await client.PutAsJsonAsync($"/api/customers/{customerId}", new
        {
            name = "Customer",
            email = "BILLING@EXAMPLE.COM"
        });

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("BILLING@EXAMPLE.COM", updated.GetProperty("email").GetString());
    }

    [Fact]
    public async Task UpdateCustomerRejectsInvalidEmailAndKeepsExistingValue()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var createResponse = await client.PostAsJsonAsync("/api/customers", new
        {
            name = "Valid Customer",
            email = "billing@example.com"
        });
        createResponse.EnsureSuccessStatusCode();
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var customerId = created.GetProperty("id").GetGuid();

        var updateResponse = await client.PutAsJsonAsync($"/api/customers/{customerId}", new
        {
            name = "Updated Customer",
            email = "not-an-email"
        });

        Assert.Equal(HttpStatusCode.BadRequest, updateResponse.StatusCode);
        Assert.Contains("Customer email must be a valid email address.",
            await updateResponse.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        var getResponse = await client.GetAsync($"/api/customers/{customerId}");
        getResponse.EnsureSuccessStatusCode();
        var unchanged = await getResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Valid Customer", unchanged.GetProperty("name").GetString());
        Assert.Equal("billing@example.com", unchanged.GetProperty("email").GetString());
    }

    [Fact]
    public async Task DeleteCustomerWithAndWithoutInvoicesReturnsExpectedStatus()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var noInvoiceResponse = await client.PostAsJsonAsync("/api/customers", new
        {
            name = "No Invoice Customer",
            email = "no-invoice@example.com"
        });
        var noInvoice = await noInvoiceResponse.Content.ReadFromJsonAsync<JsonElement>();
        var noInvoiceId = noInvoice.GetProperty("id").GetGuid();

        var deleteNoInvoice = await client.DeleteAsync($"/api/customers/{noInvoiceId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteNoInvoice.StatusCode);

        var linkedResponse = await client.PostAsJsonAsync("/api/customers", new
        {
            name = "Linked Customer",
            email = "linked@example.com"
        });
        var linked = await linkedResponse.Content.ReadFromJsonAsync<JsonElement>();
        var linkedId = linked.GetProperty("id").GetGuid();

        var invoiceResponse = await client.PostAsJsonAsync("/api/invoices", new
        {
            customerId = linkedId,
            invoiceNumber = "INV-LINKED-DELETE",
            issueDate = new DateTime(2026, 1, 1),
            dueDate = new DateTime(2026, 1, 31),
            items = Array.Empty<object>()
        });
        Assert.Equal(HttpStatusCode.Created, invoiceResponse.StatusCode);

        var deleteLinked = await client.DeleteAsync($"/api/customers/{linkedId}");
        Assert.Equal(HttpStatusCode.Conflict, deleteLinked.StatusCode);
    }

    [Fact]
    public async Task DeleteUnknownCustomerReturnsNotFound()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.DeleteAsync($"/api/customers/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetUnknownCustomerReturnsNotFoundProblem()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/customers/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task GetCustomersReturnsFirstAndSecondPages()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        foreach (var name in new[] { "Customer C", "Customer A", "Customer B" })
        {
            var createResponse = await client.PostAsJsonAsync("/api/customers", new
            {
                name,
                email = $"{name.Replace(" ", "-").ToLowerInvariant()}@example.com"
            });
            createResponse.EnsureSuccessStatusCode();
        }

        var firstResponse = await client.GetAsync("/api/customers?pageNumber=1&pageSize=2");
        var secondResponse = await client.GetAsync("/api/customers?pageNumber=2&pageSize=2");

        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);

        var firstJson = await firstResponse.Content.ReadFromJsonAsync<JsonElement>();
        var secondJson = await secondResponse.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(3, firstJson.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, firstJson.GetProperty("items").GetArrayLength());
        Assert.Equal(1, secondJson.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task GetCustomersReturnsEmptyPage()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/customers?pageNumber=5&pageSize=20");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, json.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, json.GetProperty("items").GetArrayLength());
    }

    [Theory]
    [InlineData("pageNumber=0&pageSize=20")]
    [InlineData("pageNumber=1&pageSize=0")]
    [InlineData("pageNumber=1&pageSize=101")]
    public async Task GetCustomersRejectsInvalidPagination(string query)
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/customers?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task GetCustomersSupportsPagination()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/customers?pageNumber=1&pageSize=10");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("totalCount", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }
}
