using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace InvoiceFlow.ApiTests;

public sealed class InvoicesEndpointsTests
{
    [Fact]
    public async Task CreateAndSendInvoiceReturnsSuccessfulResponses()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var customerResponse = await client.PostAsJsonAsync("/api/customers", new
        {
            name = "Invoice Customer",
            email = "billing@example.com"
        });
        var customer = await customerResponse.Content.ReadFromJsonAsync<JsonElement>();
        var customerId = customer.GetProperty("id").GetGuid();

        var createResponse = await client.PostAsJsonAsync("/api/invoices", new
        {
            customerId,
            invoiceNumber = "INV-API-001",
            issueDate = new DateTime(2026, 1, 1),
            dueDate = new DateTime(2026, 1, 31),
            items = new[]
            {
                new { description = "Consulting", quantity = 2m, unitPrice = 100m }
            }
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var invoice = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var invoiceId = invoice.GetProperty("id").GetGuid();

        var sendResponse = await client.PostAsync($"/api/invoices/{invoiceId}/send", null);

        Assert.Equal(HttpStatusCode.OK, sendResponse.StatusCode);
        Assert.Contains("sent", await sendResponse.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SendInvoiceWithoutItemsReturnsConflictProblem()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var customerResponse = await client.PostAsJsonAsync("/api/customers", new
        {
            name = "Invoice Customer",
            email = "billing@example.com"
        });
        var customer = await customerResponse.Content.ReadFromJsonAsync<JsonElement>();
        var customerId = customer.GetProperty("id").GetGuid();

        var createResponse = await client.PostAsJsonAsync("/api/invoices", new
        {
            customerId,
            invoiceNumber = "INV-API-002",
            issueDate = new DateTime(2026, 1, 1),
            dueDate = new DateTime(2026, 1, 31),
            items = Array.Empty<object>()
        });
        var invoice = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var invoiceId = invoice.GetProperty("id").GetGuid();

        var sendResponse = await client.PostAsync($"/api/invoices/{invoiceId}/send", null);

        Assert.Equal(HttpStatusCode.Conflict, sendResponse.StatusCode);
        Assert.Equal("application/problem+json", sendResponse.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task GetInvoicesReturnsEmptyPageAndInvalidPaginationProblem()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var emptyResponse = await client.GetAsync("/api/invoices?pageNumber=1&pageSize=20");
        Assert.Equal(HttpStatusCode.OK, emptyResponse.StatusCode);

        var emptyJson = await emptyResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, emptyJson.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, emptyJson.GetProperty("items").GetArrayLength());

        var invalidResponse = await client.GetAsync("/api/invoices?pageNumber=0&pageSize=20");
        Assert.Equal(HttpStatusCode.BadRequest, invalidResponse.StatusCode);
        Assert.Equal("application/problem+json", invalidResponse.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task GetInvoicesSupportsFirstAndSecondPages()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var customerResponse = await client.PostAsJsonAsync("/api/customers", new
        {
            name = "Pagination Customer",
            email = "pagination@example.com"
        });
        var customer = await customerResponse.Content.ReadFromJsonAsync<JsonElement>();
        var customerId = customer.GetProperty("id").GetGuid();

        for (var index = 1; index <= 3; index++)
        {
            var createResponse = await client.PostAsJsonAsync("/api/invoices", new
            {
                customerId,
                invoiceNumber = $"INV-PAGE-{index}",
                issueDate = new DateTime(2026, 1, index),
                dueDate = new DateTime(2026, 1, index + 10),
                items = new[]
                {
                    new { description = "Service", quantity = 2m, unitPrice = index * 10m }
                }
            });
            createResponse.EnsureSuccessStatusCode();
        }

        var firstResponse = await client.GetAsync("/api/invoices?pageNumber=1&pageSize=2");
        var secondResponse = await client.GetAsync("/api/invoices?pageNumber=2&pageSize=2");

        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);

        var firstJson = await firstResponse.Content.ReadFromJsonAsync<JsonElement>();
        var secondJson = await secondResponse.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(3, firstJson.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, firstJson.GetProperty("items").GetArrayLength());
        Assert.Equal(1, secondJson.GetProperty("items").GetArrayLength());

        var listedInvoice = secondJson.GetProperty("items")[0];
        Assert.Equal("INV-PAGE-1", listedInvoice.GetProperty("invoiceNumber").GetString());
        Assert.Equal(customerId, listedInvoice.GetProperty("customerId").GetGuid());
        Assert.Equal("Pagination Customer", listedInvoice.GetProperty("customerName").GetString());
        Assert.Equal(new DateTime(2026, 1, 1), listedInvoice.GetProperty("issueDate").GetDateTime());
        Assert.Equal(new DateTime(2026, 1, 11), listedInvoice.GetProperty("dueDate").GetDateTime());
        Assert.Equal("Draft", listedInvoice.GetProperty("status").GetString());
        Assert.Equal(20m, listedInvoice.GetProperty("subtotal").GetDecimal());
        Assert.Equal(20m, listedInvoice.GetProperty("total").GetDecimal());
        Assert.False(listedInvoice.TryGetProperty("items", out _));

        var detailResponse = await client.GetAsync(
            $"/api/invoices/{listedInvoice.GetProperty("id").GetGuid()}");
        detailResponse.EnsureSuccessStatusCode();
        var detail = await detailResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Single(detail.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task UpdateDraftInvoiceReturnsSuccessAndNonDraftReturnsConflict()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var customer = await CreateCustomerAsync(client);
        var draft = await CreateInvoiceAsync(client, customer, "INV-UPDATE-API", new DateTime(2026, 1, 1), new DateTime(2026, 1, 31), true);

        var updateResponse = await client.PutAsJsonAsync($"/api/invoices/{draft.GetProperty("id").GetGuid()}", new
        {
            issueDate = new DateTime(2026, 2, 1),
            dueDate = new DateTime(2026, 2, 28)
        });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var invoiceId = draft.GetProperty("id").GetGuid();
        var sendResponse = await client.PostAsync($"/api/invoices/{invoiceId}/send", null);
        Assert.Equal(HttpStatusCode.OK, sendResponse.StatusCode);

        var conflictResponse = await client.PutAsJsonAsync($"/api/invoices/{invoiceId}", new
        {
            issueDate = new DateTime(2026, 3, 1),
            dueDate = new DateTime(2026, 3, 31)
        });
        Assert.Equal(HttpStatusCode.Conflict, conflictResponse.StatusCode);
    }

    [Fact]
    public async Task DeleteDraftInvoiceReturnsNoContentAndSentInvoiceReturnsConflict()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var customer = await CreateCustomerAsync(client);
        var draft = await CreateInvoiceAsync(client, customer, "INV-DELETE-API", new DateTime(2026, 1, 1), new DateTime(2026, 1, 31), true);
        var draftId = draft.GetProperty("id").GetGuid();

        var deleteResponse = await client.DeleteAsync($"/api/invoices/{draftId}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var sent = await CreateInvoiceAsync(client, customer, "INV-NODELETE-API", new DateTime(2026, 1, 1), new DateTime(2026, 1, 31), true);
        var sentId = sent.GetProperty("id").GetGuid();
        var sentResponse = await client.PostAsync($"/api/invoices/{sentId}/send", null);
        Assert.Equal(HttpStatusCode.OK, sentResponse.StatusCode);

        var conflictResponse = await client.DeleteAsync($"/api/invoices/{sentId}");
        Assert.Equal(HttpStatusCode.Conflict, conflictResponse.StatusCode);
    }

    [Fact]
    public async Task DeleteUnknownInvoiceReturnsNotFound()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.DeleteAsync($"/api/invoices/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task MarkOverdueHandlesPastCurrentAndFutureDueDates()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var customer = await CreateCustomerAsync(client);
        var today = DateTime.UtcNow.Date;

        var past = await CreateInvoiceAsync(client, customer, "INV-PAST", today.AddDays(-30), today.AddDays(-1), true);
        var pastId = past.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/invoices/{pastId}/send", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/invoices/{pastId}/mark-overdue", null)).StatusCode);

        var current = await CreateInvoiceAsync(client, customer, "INV-CURRENT", today.AddDays(-30), today, true);
        var currentId = current.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/invoices/{currentId}/send", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/api/invoices/{currentId}/mark-overdue", null)).StatusCode);

        var future = await CreateInvoiceAsync(client, customer, "INV-FUTURE", today, today.AddDays(1), true);
        var futureId = future.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/invoices/{futureId}/send", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/api/invoices/{futureId}/mark-overdue", null)).StatusCode);
    }

    [Fact]
    public async Task CreateInvoiceWithUnknownCustomerReturnsNotFoundProblem()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/invoices", new
        {
            customerId = Guid.NewGuid(),
            invoiceNumber = "INV-UNKNOWN",
            issueDate = new DateTime(2026, 1, 1),
            dueDate = new DateTime(2026, 1, 31),
            items = Array.Empty<object>()
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private static async Task<JsonElement> CreateCustomerAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/customers", new
        {
            name = "Business Operations",
            email = $"business-{Guid.NewGuid()}@example.com"
        });
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<JsonElement> CreateInvoiceAsync(
        HttpClient client,
        JsonElement customer,
        string invoiceNumber,
        DateTime issueDate,
        DateTime dueDate,
        bool withItem)
    {
        var customerId = customer.GetProperty("id").GetGuid();
        var response = await client.PostAsJsonAsync("/api/invoices", new
        {
            customerId,
            invoiceNumber,
            issueDate,
            dueDate,
            items = withItem
                ? new[] { new { description = "Service", quantity = 1m, unitPrice = 10m } }
                : Array.Empty<object>()
        });
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task CreateInvoiceWithNegativeUnitPriceReturnsValidationProblem()
    {
        await using var factory = new InvoiceFlowWebApplicationFactory();
        using var client = factory.CreateClient();

        var customerResponse = await client.PostAsJsonAsync("/api/customers", new
        {
            name = "Invoice Customer",
            email = "billing@example.com"
        });
        var customer = await customerResponse.Content.ReadFromJsonAsync<JsonElement>();
        var customerId = customer.GetProperty("id").GetGuid();

        var response = await client.PostAsJsonAsync("/api/invoices", new
        {
            customerId,
            invoiceNumber = "INV-INVALID",
            issueDate = new DateTime(2026, 1, 1),
            dueDate = new DateTime(2026, 1, 31),
            items = new[]
            {
                new { description = "Invalid item", quantity = 1m, unitPrice = -1m }
            }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
