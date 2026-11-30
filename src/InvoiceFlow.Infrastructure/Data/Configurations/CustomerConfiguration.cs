using InvoiceFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InvoiceFlow.Infrastructure.Data.Configurations;

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers");

        builder.HasKey(customer => customer.Id);
        builder.Property(customer => customer.Id).ValueGeneratedNever();

        builder.Property(customer => customer.Name)
            .IsRequired()
            .HasMaxLength(200)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Property(customer => customer.Email)
            .IsRequired()
            .HasMaxLength(320)
            .UseCollation("SQL_Latin1_General_CP1_CI_AS")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(customer => customer.Email)
            .IsUnique()
            .HasDatabaseName("IX_Customers_Email");

        builder.Property(customer => customer.Phone)
            .HasMaxLength(50)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Property(customer => customer.Address)
            .HasMaxLength(500)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
