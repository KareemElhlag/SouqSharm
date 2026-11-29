using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Identity.Infrastructure.ActivityTypes;

internal sealed class ActivityTypeConfiguration : IEntityTypeConfiguration<ActivityType>
{
    public void Configure(EntityTypeBuilder<ActivityType> builder)
    {
        builder.ToTable("activity_types");
        builder.HasKey(t => t.Code);
        builder.Property(t => t.Code).ValueGeneratedNever();
        builder.Property(t => t.Name).IsRequired();

        // Initial list (agreed: all need admin approval for now). Adding an activity = new row + new module.
        builder.HasData(
            Seed("retail", 1, "Retail", "تجارة تجزئة", "Розничная торговля"),
            Seed("restaurant", 2, "Restaurant", "مطعم", "Ресторан"),
            Seed("services", 3, "Services", "خدمات", "Услуги"),
            Seed("rentals", 4, "Rentals", "تأجير", "Аренда"),
            Seed("hotel", 5, "Hotel", "فندق", "Отель"),
            Seed("tours", 6, "Tours", "رحلات سياحية", "Туры"));
    }

    private static ActivityType Seed(string code, int order, string english, string arabic, string russian) => new()
    {
        Code = ActivityCode.Create(code).Value,
        Name = LocalizedText.Create(new Dictionary<LanguageCode, string>
        {
            [LanguageCode.English] = english,
            [LanguageCode.Arabic] = arabic,
            [LanguageCode.Russian] = russian,
        }).Value,
        RequiresApproval = true,
        IsActive = true,
        SortOrder = order,
    };
}
