using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infra.Persistence.Configurations
{
    public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
    {
        public void Configure(EntityTypeBuilder<Customer> builder)
        {
            builder.ToTable("customer");
            builder.HasKey(c => c.Id);

            builder.Property(c => c.Id).HasColumnName("id");
            builder.Property(c => c.FirstName).HasColumnName("first_name").HasMaxLength(100);
            builder.Property(c => c.LastName).HasColumnName("last_name").HasMaxLength(100);
            builder.Property(c => c.Email).HasColumnName("email").HasMaxLength(255);

            builder.HasIndex(c => c.Email).IsUnique().HasDatabaseName("ux_customer_email");

            // Seed data: written into the migration, so it is inserted when migrations run.
            builder.HasData(
                new Customer { Id = 1, FirstName = "Aisha", LastName = "Tan", Email = "aisha.tan@example.com" },
                new Customer { Id = 2, FirstName = "Wei Jie", LastName = "Lim", Email = "weijie.lim@example.com" },
                new Customer { Id = 3, FirstName = "Priya", LastName = "Nair", Email = "priya.nair@example.com" });
        }
    }
}
