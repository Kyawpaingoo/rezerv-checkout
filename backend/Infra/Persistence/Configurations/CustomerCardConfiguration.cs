using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infra.Persistence.Configurations
{
    public class CustomerCardConfiguration : IEntityTypeConfiguration<CustomerCard>
    {
        public void Configure(EntityTypeBuilder<CustomerCard> builder)
        {
            builder.ToTable("customer_card");
            builder.HasKey(c => c.Id);

            builder.Property(c => c.Id).HasColumnName("id");
            builder.Property(c => c.CustomerId).HasColumnName("customer_id");
            builder.Property(c => c.CustomerToken).HasColumnName("customer_token").HasMaxLength(100);
            builder.Property(c => c.MaskedCardNo).HasColumnName("masked_card_no").HasMaxLength(30);
            builder.Property(c => c.CreatedAt).HasColumnName("created_at");

            // A repeated 2C2P notification can't save the same card twice.
            builder.HasIndex(c => new { c.CustomerId, c.CustomerToken })
                .IsUnique().HasDatabaseName("ux_customer_card_customer_token");

            builder.HasOne(c => c.Customer).WithMany()
                .HasForeignKey(c => c.CustomerId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
