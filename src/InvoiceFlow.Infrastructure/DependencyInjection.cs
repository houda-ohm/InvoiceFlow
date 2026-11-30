using InvoiceFlow.Application.Data;
using InvoiceFlow.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace InvoiceFlow.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("InvoiceFlow")
            ?? throw new InvalidOperationException(
                "The 'InvoiceFlow' connection string is not configured.");

        services.AddDbContext<InvoiceDbContext>(options =>
            options.UseSqlServer(connectionString));
        services.AddScoped<IInvoiceFlowDbContext>(provider =>
            provider.GetRequiredService<InvoiceDbContext>());

        return services;
    }
}
