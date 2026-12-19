using FlooringManager.Domain.Jobs;
using FlooringManager.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FlooringManager.Infrastructure.Persistence.Configurations;

public sealed class JobNoteConfiguration : IEntityTypeConfiguration<JobNote>
{
    public void Configure(EntityTypeBuilder<JobNote> b)
    {
        b.ToTable("job_notes");
        b.HasKey(x => x.Id);

        b.Property(x => x.CompanyId).IsRequired();
        b.Property(x => x.JobId).IsRequired();
        b.Property(x => x.AuthorUserId).IsRequired();
        b.Property(x => x.Text).HasMaxLength(JobNote.MaxTextLength).IsRequired();
        b.Property(x => x.CreatedAt).IsRequired();

        b.HasIndex(x => new { x.JobId, x.CreatedAt });

        b.HasOne<Job>()
            .WithMany()
            .HasForeignKey(x => x.JobId)
            .OnDelete(DeleteBehavior.Cascade);

        // A user who wrote notes cannot be hard-deleted out from under them; users
        // are deactivated instead, which keeps the author name on the history.
        b.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.AuthorUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
