using InvoiceFlow.Application.Data;
using InvoiceFlow.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace InvoiceFlow.ApiTests;

public sealed class InvoiceFlowWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _environmentName;

    public InvoiceFlowWebApplicationFactory(string environmentName = "Testing")
    {
        _environmentName = environmentName;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_environmentName);
        builder.UseSetting(
            "ConnectionStrings:InvoiceFlow",
            "Server=DESKTOP-CJ246RS\\SQLEXPRESS01;Database=InvoiceFlowTests;Trusted_Connection=True");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:InvoiceFlow"] = "Server=DESKTOP-CJ246RS\\SQLEXPRESS01;Database=InvoiceFlowTests;Trusted_Connection=True"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<InvoiceDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<InvoiceDbContext>>();
            services.RemoveAll<InvoiceDbContext>();
            services.RemoveAll<IInvoiceFlowDbContext>();

            var databaseName = $"InvoiceFlowTests-{Guid.NewGuid()}";
            services.AddDbContext<InvoiceDbContext>(options =>
                options.UseInMemoryDatabase(databaseName));
            services.AddScoped<IInvoiceFlowDbContext>(provider =>
                provider.GetRequiredService<InvoiceDbContext>());
        });
    }

}
