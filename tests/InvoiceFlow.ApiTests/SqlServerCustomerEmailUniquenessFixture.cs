using InvoiceFlow.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace InvoiceFlow.ApiTests;

public sealed class SqlServerCustomerEmailUniquenessFixture : IAsyncLifetime
{
    private SqlServerInvoiceFlowWebApplicationFactory? _factory;

    public SqlServerInvoiceFlowWebApplicationFactory Factory =>
        _factory ?? throw new InvalidOperationException("The SQL Server test database is not configured.");

    public async Task InitializeAsync()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(
                SqlServerInvoiceFlowWebApplicationFactory.ConnectionStringEnvironmentVariable)))
        {
            return;
        }

        _factory = new SqlServerInvoiceFlowWebApplicationFactory();
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<InvoiceDbContext>();

        if (!string.Equals(
                context.Database.GetDbConnection().Database,
                SqlServerInvoiceFlowWebApplicationFactory.TestDatabaseName,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The SQL Server integration test database is not the expected test database.");
        }

        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SqlServerCustomerEmailUniquenessCollection
    : ICollectionFixture<SqlServerCustomerEmailUniquenessFixture>
{
    public const string Name = "SQL Server customer email uniqueness";
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class SqlServerIntegrationFactAttribute : FactAttribute
{
    public SqlServerIntegrationFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(
                SqlServerInvoiceFlowWebApplicationFactory.ConnectionStringEnvironmentVariable)))
        {
            Skip = $"Set {SqlServerInvoiceFlowWebApplicationFactory.ConnectionStringEnvironmentVariable} to run this SQL Server integration test.";
        }
    }
}
