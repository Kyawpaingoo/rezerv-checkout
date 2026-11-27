using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infra.Persistence.Configurations
{
    public class ProductConfiguration : IEntityTypeConfiguration<Product>
    {
        public void Configure(EntityTypeBuilder<Product> builder)
        {
            builder.ToTable("product");
            builder.HasKey(p => p.Id);

            builder.Property(p => p.Id).HasColumnName("id");
            builder.Property(p => p.Name).HasColumnName("name").HasMaxLength(150);
            builder.Property(p => p.Description).HasColumnName("description").HasMaxLength(500);
            builder.Property(p => p.Price).HasColumnName("price").HasPrecision(12, 2);
            builder.Property(p => p.Currency).HasColumnName("currency").HasColumnType("char(3)");
            builder.Property(p => p.PaymentType).HasColumnName("payment_type")
                .HasConversion<string>()
                .HasColumnType("enum('OneTime','Recurring')");

            builder.HasData(
                new Product
                {
                    Id = 1, Name = "Drop-in Class", Description = "Single 60-minute group class.",
                    Price = 25.00m, Currency = "SGD", PaymentType = PaymentType.OneTime
                },
                new Product
                {
                    Id = 2, Name = "Personal Training Session", Description = "One-to-one 60-minute session.",
                    Price = 80.00m, Currency = "SGD", PaymentType = PaymentType.OneTime
                },
                new Product
                {
                    Id = 3, Name = "Monthly Membership", Description = "Unlimited classes, billed monthly.",
                    Price = 120.00m, Currency = "SGD", PaymentType = PaymentType.Recurring
                },
                new Product
                {
                    Id = 4, Name = "Annual Membership", Description = "Unlimited classes, billed yearly.",
                    Price = 1200.00m, Currency = "SGD", PaymentType = PaymentType.Recurring
                });
        }
    }
}
