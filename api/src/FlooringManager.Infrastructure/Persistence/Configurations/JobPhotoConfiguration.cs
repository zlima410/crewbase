using FlooringManager.Domain.Jobs;
using FlooringManager.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FlooringManager.Infrastructure.Persistence.Configurations;

public sealed class JobPhotoConfiguration : IEntityTypeConfiguration<JobPhoto>
{
    public void Configure(EntityTypeBuilder<JobPhoto> b)
    {
        b.ToTable("job_photos");
        b.HasKey(x => x.Id);

        b.Property(x => x.CompanyId).IsRequired();
        b.Property(x => x.JobId).IsRequired();
        b.Property(x => x.StoragePath).HasMaxLength(300).IsRequired();
        b.Property(x => x.Category).HasConversion<int>().IsRequired();
        b.Property(x => x.Caption).HasMaxLength(JobPhoto.MaxCaptionLength);
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.Property(x => x.ByteSize).IsRequired();
        b.Property(x => x.Status).HasConversion<int>().IsRequired();
        b.Property(x => x.UploadedByUserId).IsRequired();
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => x.StoragePath).IsUnique();
        b.HasIndex(x => new { x.JobId, x.Status, x.CreatedAt });
        // The cleanup sweep looks for stale Pending rows across all companies.
        b.HasIndex(x => new { x.Status, x.CreatedAt });

        b.HasOne<Job>()
            .WithMany()
            .HasForeignKey(x => x.JobId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UploadedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
