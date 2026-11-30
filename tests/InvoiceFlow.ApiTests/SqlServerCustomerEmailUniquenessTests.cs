using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InvoiceFlow.Api.Middleware;
using InvoiceFlow.Domain.Entities;
using InvoiceFlow.Infrastructure.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace InvoiceFlow.ApiTests;

[Collection(SqlServerCustomerEmailUniquenessCollection.Name)]
public sealed class SqlServerCustomerEmailUniquenessTests(
    SqlServerCustomerEmailUniquenessFixture fixture) : IAsyncLifetime
{
    private readonly List<Guid> _customerIds = [];
    private HttpClient _client = null!;

    public Task InitializeAsync()
    {
        _client = fixture.Factory.CreateClient();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        foreach (var customerId in _customerIds)
        {
            var response = await _client.DeleteAsync($"/api/customers/{customerId}");
            if (response.StatusCode is not HttpStatusCode.NoContent and not HttpStatusCode.NotFound)
            {
                throw new InvalidOperationException(
                    $"Test cleanup for customer '{customerId}' failed with status {(int)response.StatusCode}.");
            }
        }

        _client.Dispose();
    }

    [SqlServerIntegrationFact]
    public async Task CreateCustomerWithNewEmailSucceeds()
    {
        var email = NewEmail();

        var customerId = await CreateCustomerAsync(email);

        Assert.NotEqual(Guid.Empty, customerId);
    }

    [SqlServerIntegrationFact]
    public async Task CreateCustomerWithCaseVariantEmailReturnsConflict()
    {
        var email = NewEmail();
        await CreateCustomerAsync(email);

        var duplicateResponse = await PostCustomerAsync(email.ToUpperInvariant());

        AssertConflictWithoutDatabaseDetails(duplicateResponse);
    }

    [SqlServerIntegrationFact]
    public async Task UpdatingToAnotherCustomersEmailReturnsConflict()
    {
        var firstEmail = NewEmail();
        var secondEmail = NewEmail();
        await CreateCustomerAsync(firstEmail);
        var secondId = await CreateCustomerAsync(secondEmail);

        var response = await _client.PutAsJsonAsync($"/api/customers/{secondId}", new
        {
            name = "Second Customer",
            email = firstEmail.ToUpperInvariant()
        });

        AssertConflictWithoutDatabaseDetails(response);

        var unchangedResponse = await _client.GetAsync($"/api/customers/{secondId}");
        unchangedResponse.EnsureSuccessStatusCode();
        var unchanged = await unchangedResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(secondEmail, unchanged.GetProperty("email").GetString());
    }

    [SqlServerIntegrationFact]
    public async Task UpdatingWhileRetainingOwnEmailSucceeds()
    {
        var email = NewEmail();
        var customerId = await CreateCustomerAsync(email);

        var response = await _client.PutAsJsonAsync($"/api/customers/{customerId}", new
        {
            name = "Updated Customer",
            email = email.ToUpperInvariant()
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(email.ToUpperInvariant(), updated.GetProperty("email").GetString());
    }

    [SqlServerIntegrationFact]
    public async Task UniqueIndexRejectsCaseVariantDuplicateAndHandlerReturnsSafeConflict()
    {
        var email = NewEmail();
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<InvoiceDbContext>();

        var firstCustomer = new Customer("First Customer", email);
        var duplicateCustomer = new Customer("Duplicate Customer", email.ToUpperInvariant());
        _customerIds.Add(firstCustomer.Id);
        _customerIds.Add(duplicateCustomer.Id);

        context.Customers.Add(firstCustomer);
        await context.SaveChangesAsync();

        context.Customers.Add(duplicateCustomer);
        var exception = await Assert.ThrowsAsync<DbUpdateException>(() =>
            context.SaveChangesAsync());
        var sqlException = FindSqlException(exception);

        Assert.NotNull(sqlException);
        Assert.True(sqlException.Number is 2601 or 2627);

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Method = HttpMethods.Post;
        httpContext.Request.Path = "/api/customers";
        httpContext.Response.Body = new MemoryStream();
        var handler = new ProblemDetailsExceptionHandler(
            NullLogger<ProblemDetailsExceptionHandler>.Instance);

        Assert.True(await handler.TryHandleAsync(httpContext, exception, CancellationToken.None));
        Assert.Equal(StatusCodes.Status409Conflict, httpContext.Response.StatusCode);
        httpContext.Response.Body.Position = 0;
        using var problem = await JsonDocument.ParseAsync(httpContext.Response.Body);
        var detail = problem.RootElement.GetProperty("detail").GetString();
        Assert.Equal("A record with these unique values already exists.", detail);
        Assert.DoesNotContain("IX_Customers_Email", detail, StringComparison.Ordinal);
        Assert.DoesNotContain(email, detail, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<Guid> CreateCustomerAsync(string email)
    {
        var response = await PostCustomerAsync(email);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var customer = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = customer.GetProperty("id").GetGuid();
        _customerIds.Add(id);
        return id;
    }

    private Task<HttpResponseMessage> PostCustomerAsync(string email) =>
        _client.PostAsJsonAsync("/api/customers", new
        {
            name = "SQL Server Test Customer",
            email
        });

    private static void AssertConflictWithoutDatabaseDetails(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private static string NewEmail() => $"sql-test-{Guid.NewGuid():N}@example.com";

    private static SqlException? FindSqlException(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException!)
        {
            if (current is SqlException sqlException)
            {
                return sqlException;
            }
        }

        return null;
    }
}
