using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Bookables.Domain.Details;

/// <summary>
/// The part that differs per kind, stored as jsonb with a version ("v"). Instances are built only by
/// <see cref="DetailsJson.Read"/>, which validates every field; texts are <see cref="LocalizedText"/> in the source
/// language and are completed by the team at approval, like the content.
/// </summary>
public abstract class BookableDetails
{
    /// <summary>The version every write uses. Older stored versions are upgraded on read (see <see cref="DetailsJson"/>).</summary>
    public const int CurrentVersion = 1;

    public abstract BookableKind Kind { get; }

    /// <summary>Every translatable text in the details.</summary>
    public abstract IEnumerable<LocalizedText> Texts();

    public LanguageCode? FirstMissingLanguage(IEnumerable<LanguageCode> required) => Translations.FirstMissing(required, Texts());
}

public sealed record WeeklySchedule(string Type, IReadOnlyList<string> Days, IReadOnlyList<TimeOnly> StartTimes)
{
    public const string Weekly = "weekly";
    public const string Daily = "daily";
    public const string OnRequest = "on_request";
}

public sealed record GroupCapacity(int MinPeople, int MaxPeople);

public sealed record Pickup(bool Available, decimal? PriceAmount);

/// <summary>Activity: diving trip, safari, boat tour… Coordinates are the bookable's location; the address is here.</summary>
public sealed class ActivityDetails : BookableDetails
{
    internal ActivityDetails()
    {
    }

    public override BookableKind Kind => BookableKind.Activity;

    public LocalizedText? MeetingPointAddress { get; internal init; }

    public WeeklySchedule Schedule { get; internal init; } = null!;

    public GroupCapacity Capacity { get; internal init; } = null!;

    public int? MinAge { get; internal init; }

    /// <summary>easy, moderate or hard.</summary>
    public string? Difficulty { get; internal init; }

    public IReadOnlyList<LanguageCode> GuideLanguages { get; internal init; } = [];

    public IReadOnlyList<LocalizedText> Includes { get; internal init; } = [];

    public IReadOnlyList<LocalizedText> Excludes { get; internal init; } = [];

    public IReadOnlyList<LocalizedText> Requirements { get; internal init; } = [];

    public Pickup? Pickup { get; internal init; }

    public override IEnumerable<LocalizedText> Texts() =>
        new[] { MeetingPointAddress }.OfType<LocalizedText>().Concat(Includes).Concat(Excludes).Concat(Requirements);
}

public sealed record Certificate(bool Issued, string? Issuer);

public sealed record CourseSessions(int Count, int MinutesEach);

/// <summary>One start date of a course and its seats (shown; the team confirms seats on WhatsApp in v1).</summary>
public sealed record Intake(DateOnly StartsOn, int Seats);

public sealed record SyllabusItem(LocalizedText Title, int Minutes);

public sealed record Instructor(string Name, LocalizedText? Bio);

/// <summary>Course: PADI diving, languages, training…</summary>
public sealed class CourseDetails : BookableDetails
{
    internal CourseDetails()
    {
    }

    public override BookableKind Kind => BookableKind.Course;

    /// <summary>beginner, intermediate, advanced or all.</summary>
    public string Level { get; internal init; } = string.Empty;

    /// <summary>The language the course is taught in.</summary>
    public LanguageCode Language { get; internal init; }

    public Certificate? Certificate { get; internal init; }

    public CourseSessions Sessions { get; internal init; } = null!;

    public IReadOnlyList<Intake> Intakes { get; internal init; } = [];

    public IReadOnlyList<SyllabusItem> Syllabus { get; internal init; } = [];

    public IReadOnlyList<LocalizedText> Prerequisites { get; internal init; } = [];

    public Instructor? Instructor { get; internal init; }

    /// <summary>The last start date (null without intakes): "starts from" filters compare against it, so it never goes stale.</summary>
    public DateOnly? LastIntakeOn => Intakes.Count == 0 ? null : Intakes.Max(i => i.StartsOn);

    public override IEnumerable<LocalizedText> Texts() =>
        Syllabus.Select(s => s.Title)
            .Concat(Prerequisites)
            .Concat(new[] { Instructor?.Bio }.OfType<LocalizedText>());
}

public sealed record ServiceArea(IReadOnlyList<string> Areas, int? RadiusKm);

public sealed record Availability(IReadOnlyList<string> Days, TimeOnly From, TimeOnly To);

/// <summary>An option the customer may pick (deep clean, windows…), priced in the store currency.</summary>
public sealed record ServiceOption(string Code, LocalizedText Name, decimal PriceAmount);

/// <summary>Service: plumbing, cleaning, massage, repairs…</summary>
public sealed class ServiceDetails : BookableDetails
{
    internal ServiceDetails()
    {
    }

    public override BookableKind Kind => BookableKind.Service;

    public ServiceArea? ServiceArea { get; internal init; }

    public Availability Availability { get; internal init; } = null!;

    /// <summary>How long before the visit the request must come.</summary>
    public int LeadTimeHours { get; internal init; }

    public IReadOnlyList<ServiceOption> Options { get; internal init; } = [];

    public IReadOnlyList<LocalizedText> Includes { get; internal init; } = [];

    public override IEnumerable<LocalizedText> Texts() => Options.Select(o => o.Name).Concat(Includes);
}
