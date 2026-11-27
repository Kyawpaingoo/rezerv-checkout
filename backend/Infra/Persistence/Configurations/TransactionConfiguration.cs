using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infra.Persistence.Configurations
{
    public class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
    {
        public void Configure(EntityTypeBuilder<Transaction> builder)
        {
            builder.ToTable("transaction");
            builder.HasKey(t => t.Id);

            builder.Property(t => t.Id).HasColumnName("id");                 // long → BIGINT AUTO_INCREMENT
            builder.Property(t => t.CustomerId).HasColumnName("customer_id");
            builder.Property(t => t.ProductId).HasColumnName("product_id");
            builder.Property(t => t.CustomerCardId).HasColumnName("customer_card_id");
            builder.Property(t => t.InvoiceNo).HasColumnName("invoice_no").HasMaxLength(50);
            builder.Property(t => t.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(100);
            builder.Property(t => t.Amount).HasColumnName("amount").HasPrecision(12, 2);
            builder.Property(t => t.Currency).HasColumnName("currency").HasColumnType("char(3)");
            builder.Property(t => t.Status).HasColumnName("status")
                .HasConversion<string>()
                .HasColumnType("enum('Pending','Succeeded','Failed')");
            builder.Property(t => t.PaymentToken).HasColumnName("payment_token").HasMaxLength(255);
            builder.Property(t => t.PaymentChannel).HasColumnName("payment_channel").HasMaxLength(20);
            builder.Property(t => t.MaskedCardNo).HasColumnName("masked_card_no").HasMaxLength(30);
            builder.Property(t => t.ProviderRef).HasColumnName("provider_ref").HasMaxLength(50);
            builder.Property(t => t.RespCode).HasColumnName("resp_code").HasMaxLength(10);
            builder.Property(t => t.RespDesc).HasColumnName("resp_desc").HasMaxLength(100);
            builder.Property(t => t.CreatedAt).HasColumnName("created_at");
            builder.Property(t => t.PaidAt).HasColumnName("paid_at");
            builder.Property(t => t.RedirectUrl).HasColumnName("redirect_url").HasMaxLength(500);

            // Last line of defence against double charges if the Redis lock fails.
            builder.HasIndex(t => t.IdempotencyKey).IsUnique().HasDatabaseName("ux_transaction_idempotency_key");
            builder.HasIndex(t => t.InvoiceNo).IsUnique().HasDatabaseName("ux_transaction_invoice_no");

            // Restrict: payment records must never be deleted along with a customer, product or card.
            builder.HasOne(t => t.Customer).WithMany()
                .HasForeignKey(t => t.CustomerId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(t => t.Product).WithMany()
                .HasForeignKey(t => t.ProductId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(t => t.CustomerCard).WithMany()
                .HasForeignKey(t => t.CustomerCardId).OnDelete(DeleteBehavior.Restrict);

        }
    }
}
