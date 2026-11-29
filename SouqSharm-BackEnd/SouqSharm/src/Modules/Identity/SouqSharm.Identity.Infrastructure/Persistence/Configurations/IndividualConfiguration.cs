using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.JobSeekers;
using SouqSharm.Identity.Domain.ValueObjects;

namespace SouqSharm.Identity.Infrastructure.Persistence.Configurations;

internal sealed class IndividualConfiguration : IEntityTypeConfiguration<Individual>
{
    public void Configure(EntityTypeBuilder<Individual> builder)
    {
        builder.ToTable("individuals");

        builder.Property(i => i.FirstName).HasMaxLength(PersonName.MaxLength).IsRequired();
        builder.Property(i => i.LastName).HasMaxLength(PersonName.MaxLength).IsRequired();
        builder.Property(i => i.City).HasMaxLength(100);
        builder.Property(i => i.AvatarFileKey).HasMaxLength(500);
        builder.Ignore(i => i.IsJobSeeker);

        builder.HasMany(i => i.Addresses)
            .WithOne()
            .HasForeignKey("IndividualId")
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(i => i.Addresses).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasOne(i => i.JobSeekerProfile)
            .WithOne()
            .HasForeignKey<JobSeekerProfile>(p => p.Id)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class IndividualAddressConfiguration : IEntityTypeConfiguration<IndividualAddress>
{
    public void Configure(EntityTypeBuilder<IndividualAddress> builder)
    {
        builder.ToTable("individual_addresses");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.Label).HasMaxLength(50).IsRequired();
        builder.Property(a => a.City).HasMaxLength(100).IsRequired();
        builder.Property(a => a.Area).HasMaxLength(100).IsRequired();
        builder.Property(a => a.Street).HasMaxLength(200).IsRequired();
        builder.Property(a => a.Building).HasMaxLength(100);
    }
}

internal sealed class JobSeekerProfileConfiguration : IEntityTypeConfiguration<JobSeekerProfile>
{
    public void Configure(EntityTypeBuilder<JobSeekerProfile> builder)
    {
        builder.ToTable("job_seeker_profiles");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName("individual_id").ValueGeneratedNever();

        builder.Property(p => p.Headline).HasMaxLength(JobSeekerProfile.MaxHeadlineLength).IsRequired();
        builder.Property(p => p.CurrentJobTitle).HasMaxLength(150);
        builder.Property(p => p.Bio).HasMaxLength(2000);
        builder.Property(p => p.ResumeFileKey).HasMaxLength(500);
        builder.Property(p => p.Availability).HasConversion<string>().HasMaxLength(20);

        // text[] columns (PostgreSQL arrays).
        builder.PrimitiveCollection(p => p.Skills).HasField("_skills").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.PrimitiveCollection(p => p.Languages).HasField("_languages").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.OwnsOne(p => p.ExpectedSalary, salary =>
        {
            salary.Property(m => m.Amount).HasColumnName("expected_salary_amount");
            salary.Property(m => m.Currency).HasColumnName("expected_salary_currency");
        });

        // Employers search visible job seekers only.
        builder.HasIndex(p => p.IsVisibleToEmployers).HasFilter("is_visible_to_employers = true");
    }
}
