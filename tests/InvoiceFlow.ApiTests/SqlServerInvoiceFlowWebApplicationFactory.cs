using InvoiceFlow.Application.Data;
using InvoiceFlow.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace InvoiceFlow.ApiTests;

public sealed class SqlServerInvoiceFlowWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string ConnectionStringEnvironmentVariable = "INVOICEFLOW_TEST_CONNECTION_STRING";
    public const string TestDatabaseName = "InvoiceFlowDb_Test";

    private const string ExpectedDataSource = @"DESKTOP-CJ246RS\SQLEXPRESS01";
    private readonly string _connectionString;

    public SqlServerInvoiceFlowWebApplicationFactory()
    {
        var configuredConnectionString = Environment.GetEnvironmentVariable(
            ConnectionStringEnvironmentVariable);

        if (string.IsNullOrWhiteSpace(configuredConnectionString))
        {
            throw new InvalidOperationException(
                $"Set {ConnectionStringEnvironmentVariable} to run SQL Server integration tests.");
        }

        var connectionStringBuilder = new SqlConnectionStringBuilder(configuredConnectionString);
        if (!string.Equals(connectionStringBuilder.DataSource, ExpectedDataSource, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(connectionStringBuilder.InitialCatalog, TestDatabaseName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"SQL Server integration tests require the configured server and {TestDatabaseName} database.");
        }

        _connectionString = connectionStringBuilder.ConnectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<InvoiceDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<InvoiceDbContext>>();
            services.RemoveAll<InvoiceDbContext>();
            services.RemoveAll<IInvoiceFlowDbContext>();

            services.AddDbContext<InvoiceDbContext>(options =>
                options.UseSqlServer(_connectionString));
            services.AddScoped<IInvoiceFlowDbContext>(provider =>
                provider.GetRequiredService<InvoiceDbContext>());
        });
    }
}
