using InvoiceFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InvoiceFlow.Infrastructure.Data.Configurations;

public sealed class InvoiceItemConfiguration : IEntityTypeConfiguration<InvoiceItem>
{
    public void Configure(EntityTypeBuilder<InvoiceItem> builder)
    {
        builder.ToTable("InvoiceItems");

        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).ValueGeneratedNever();

        builder.Property(item => item.Description)
            .IsRequired()
            .HasMaxLength(500)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Property(item => item.Quantity)
            .IsRequired()
            .HasPrecision(18, 2)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Property(item => item.UnitPrice)
            .IsRequired()
            .HasPrecision(18, 2)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(item => item.Subtotal);

        builder.Property<Guid>("InvoiceId");
    }
}
