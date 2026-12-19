using FlooringManager.Domain.Customers;
using FlooringManager.Domain.Invoices;
using FlooringManager.Domain.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FlooringManager.Infrastructure.Persistence.Configurations;

public sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> b)
    {
        b.ToTable("invoices");
        b.HasKey(x => x.Id);

        b.Property(x => x.CompanyId).IsRequired();
        b.Property(x => x.JobId).IsRequired();
        b.Property(x => x.CustomerId).IsRequired();

        b.Property(x => x.InvoiceNumber).HasMaxLength(50).IsRequired();
        b.Property(x => x.Status).HasConversion<int>().IsRequired();

        b.Property(x => x.Amount).HasPrecision(18, 2);
        b.Property(x => x.AmountPaid).HasPrecision(18, 2);
        b.Property(x => x.DueDate).IsRequired();

        b.Property(x => x.Notes).HasMaxLength(Invoice.MaxNotesLength);
        b.Property(x => x.CreatedAt).IsRequired();
        b.Property(x => x.UpdatedAt).IsRequired();

        b.Ignore(x => x.BalanceDue);

        b.HasIndex(x => new { x.CompanyId, x.InvoiceNumber }).IsUnique();
        b.HasIndex(x => new { x.CompanyId, x.Status, x.DueDate });
        // One invoice per job; the unique index is the backstop for two tabs racing.
        b.HasIndex(x => x.JobId).IsUnique();

        b.HasOne<Job>()
            .WithMany()
            .HasForeignKey(x => x.JobId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne<Customer>()
            .WithMany()
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
