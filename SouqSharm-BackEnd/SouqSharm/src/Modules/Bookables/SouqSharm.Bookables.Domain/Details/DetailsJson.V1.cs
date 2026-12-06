namespace SouqSharm.Bookables.Domain.Details;

/// <summary>The v1 JSON shapes of the details (the stored and request contract).</summary>
public static partial class DetailsJson
{
    // ---- v1 shapes (the JSON contract; never change a shipped version, add V2 instead) ---------------------------

    private sealed record ActivityV1(
        int? V,
        MeetingPointV1? MeetingPoint,
        ScheduleV1? Schedule,
        CapacityV1? Capacity,
        int? MinAge,
        string? Difficulty,
        List<string>? GuideLanguages,
        List<Dictionary<string, string>>? Includes,
        List<Dictionary<string, string>>? Excludes,
        List<Dictionary<string, string>>? Requirements,
        PickupV1? Pickup);

    private sealed record MeetingPointV1(Dictionary<string, string>? Address);

    private sealed record ScheduleV1(string? Type, List<string>? Days, List<string>? StartTimes);

    private sealed record CapacityV1(int? MinPeople, int? MaxPeople);

    private sealed record PickupV1(bool? Available, decimal? PriceAmount);

    private sealed record CourseV1(
        int? V,
        string? Level,
        string? Language,
        CertificateV1? Certificate,
        SessionsV1? Sessions,
        List<IntakeV1>? Intakes,
        List<SyllabusV1>? Syllabus,
        List<Dictionary<string, string>>? Prerequisites,
        InstructorV1? Instructor);

    private sealed record CertificateV1(bool? Issued, string? Issuer);

    private sealed record SessionsV1(int? Count, int? MinutesEach);

    private sealed record IntakeV1(string? StartsOn, int? Seats);

    private sealed record SyllabusV1(Dictionary<string, string>? Title, int? Minutes);

    private sealed record InstructorV1(string? Name, Dictionary<string, string>? Bio);

    private sealed record ServiceV1(
        int? V,
        ServiceAreaV1? ServiceArea,
        AvailabilityV1? Availability,
        int? LeadTimeHours,
        List<OptionV1>? Options,
        List<Dictionary<string, string>>? Includes);

    private sealed record ServiceAreaV1(List<string>? Areas, int? RadiusKm);

    private sealed record AvailabilityV1(List<string>? Days, string? From, string? To);

    private sealed record OptionV1(string? Code, Dictionary<string, string>? Name, decimal? PriceAmount);
}
