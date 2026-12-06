using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Errors;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Bookables.Domain.Details;

/// <summary>
/// The one way details are read and written (requests, the jsonb column, tests).
/// <list type="bullet">
/// <item>Strict: unknown fields are refused, every field is checked; a failure names the field ("capacity.maxPeople").</item>
/// <item>Versioned: "v" in the JSON (missing = current). An older version is upgraded on read by the chain in
/// <see cref="Upcasters"/> (v → v+1), so old rows keep working; writes always use <see cref="BookableDetails.CurrentVersion"/>.
/// A breaking change adds a new V(n+1) shape, an upcaster from n, then a data migration that rewrites old rows.</item>
/// </list>
/// </summary>
public static partial class DetailsJson
{
    public const int MaxTextLength = 500;
    public const int MaxListItems = 30;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private static readonly string[] WeekDays = ["sat", "sun", "mon", "tue", "wed", "thu", "fri"];

    /// <summary>Version n → n+1. Empty while only v1 exists; the first breaking change adds entry 1.</summary>
    private static readonly IReadOnlyDictionary<int, Func<JsonObject, JsonObject>> Upcasters = new Dictionary<int, Func<JsonObject, JsonObject>>();

    /// <summary>Validates <paramref name="json"/> as the details of <paramref name="kind"/>.</summary>
    public static Result<BookableDetails> Read(BookableKind kind, string? json)
    {
        JsonObject? root;
        try
        {
            root = JsonNode.Parse(string.IsNullOrWhiteSpace(json) ? "null" : json) as JsonObject;
        }
        catch (JsonException)
        {
            return BookableErrors.DetailsMalformed;
        }

        if (root is null)
        {
            return BookableErrors.DetailsMalformed;
        }

        var version = BookableDetails.CurrentVersion;
        if (root["v"] is { } v && !(v is JsonValue value && value.TryGetValue(out version)))
        {
            return BookableErrors.DetailsField("v");
        }

        if (version < 1 || version > BookableDetails.CurrentVersion)
        {
            return BookableErrors.DetailsVersionUnsupported(version);
        }

        for (var from = version; from < BookableDetails.CurrentVersion; from++)
        {
            root = Upcasters[from](root);
        }

        root["v"] = BookableDetails.CurrentVersion;
        try
        {
            var reader = new Reader();
            BookableDetails details = kind switch
            {
                BookableKind.Activity => reader.Activity(root.Deserialize<ActivityV1>(Options)!),
                BookableKind.Course => reader.Course(root.Deserialize<CourseV1>(Options)!),
                BookableKind.Service => reader.Service(root.Deserialize<ServiceV1>(Options)!),
                _ => throw new ArgumentOutOfRangeException(nameof(kind)),
            };

            return reader.Failed is { } field ? BookableErrors.DetailsField(field) : details;
        }
        catch (JsonException exception)
        {
            return BookableErrors.DetailsField(FieldOf(exception.Path));
        }
    }

    /// <summary>The stored form, always with the current "v".</summary>
    public static string Write(BookableDetails details) => Serialize(details, Iso);

    /// <summary>The details with every text emptied: equal shapes mean only texts differ (what the team may change at approval).</summary>
    public static string Shape(BookableDetails details) => Serialize(details, _ => new Dictionary<string, string>());

    private static string Serialize(BookableDetails details, Func<LocalizedText, Dictionary<string, string>> text)
    {
        ArgumentNullException.ThrowIfNull(details);
        object stored = details switch
        {
            ActivityDetails a => new ActivityV1(
                BookableDetails.CurrentVersion,
                a.MeetingPointAddress is null ? null : new MeetingPointV1(text(a.MeetingPointAddress)),
                new ScheduleV1(a.Schedule.Type, [.. a.Schedule.Days], a.Schedule.StartTimes.Select(Time).ToList()),
                new CapacityV1(a.Capacity.MinPeople, a.Capacity.MaxPeople),
                a.MinAge,
                a.Difficulty,
                a.GuideLanguages.Select(l => l.ToIsoCode()).ToList(),
                a.Includes.Select(text).ToList(),
                a.Excludes.Select(text).ToList(),
                a.Requirements.Select(text).ToList(),
                a.Pickup is null ? null : new PickupV1(a.Pickup.Available, a.Pickup.PriceAmount)),
            CourseDetails c => new CourseV1(
                BookableDetails.CurrentVersion,
                c.Level,
                c.Language.ToIsoCode(),
                c.Certificate is null ? null : new CertificateV1(c.Certificate.Issued, c.Certificate.Issuer),
                new SessionsV1(c.Sessions.Count, c.Sessions.MinutesEach),
                c.Intakes.Select(i => new IntakeV1(i.StartsOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), i.Seats)).ToList(),
                c.Syllabus.Select(s => new SyllabusV1(text(s.Title), s.Minutes)).ToList(),
                c.Prerequisites.Select(text).ToList(),
                c.Instructor is null ? null : new InstructorV1(c.Instructor.Name, c.Instructor.Bio is null ? null : text(c.Instructor.Bio))),
            ServiceDetails s => new ServiceV1(
                BookableDetails.CurrentVersion,
                s.ServiceArea is null ? null : new ServiceAreaV1([.. s.ServiceArea.Areas], s.ServiceArea.RadiusKm),
                new AvailabilityV1([.. s.Availability.Days], Time(s.Availability.From), Time(s.Availability.To)),
                s.LeadTimeHours,
                s.Options.Select(o => new OptionV1(o.Code, text(o.Name), o.PriceAmount)).ToList(),
                s.Includes.Select(text).ToList()),
            _ => throw new ArgumentOutOfRangeException(nameof(details)),
        };

        return JsonSerializer.Serialize(stored, stored.GetType(), Options);
    }

    private static Dictionary<string, string> Iso(LocalizedText text) => text.Values.ToDictionary(p => p.Key.ToIsoCode(), p => p.Value);

    private static string Time(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    private static string FieldOf(string? path)
    {
        var field = (path ?? "$").TrimStart('$').TrimStart('.');
        return field.Length == 0 ? "$" : field;
    }

    /// <summary>Reads the v1 shapes into domain values; the first invalid field is kept in <see cref="Failed"/>.</summary>
    private sealed class Reader
    {
        public string? Failed { get; private set; }

        public ActivityDetails Activity(ActivityV1 dto)
        {
            var schedule = dto.Schedule;
            var type = Choice(schedule?.Type, "schedule.type", WeeklySchedule.Weekly, WeeklySchedule.Daily, WeeklySchedule.OnRequest);
            var days = Days(schedule?.Days, "schedule.days", required: type == WeeklySchedule.Weekly);
            var times = Times(schedule?.StartTimes, "schedule.startTimes", required: type != WeeklySchedule.OnRequest);
            var min = Int(dto.Capacity?.MinPeople ?? 1, "capacity.minPeople", 1, 500);
            var max = Int(dto.Capacity?.MaxPeople, "capacity.maxPeople", 1, 500);
            if (max < min)
            {
                Fail("capacity.maxPeople");
            }

            return new ActivityDetails
            {
                MeetingPointAddress = dto.MeetingPoint is null ? null : Text(dto.MeetingPoint.Address, "meetingPoint.address"),
                Schedule = new WeeklySchedule(type, days, times),
                Capacity = new GroupCapacity(min, max),
                MinAge = dto.MinAge is null ? null : Int(dto.MinAge, "minAge", 0, 99),
                Difficulty = dto.Difficulty is null ? null : Choice(dto.Difficulty, "difficulty", "easy", "moderate", "hard"),
                GuideLanguages = Languages(dto.GuideLanguages, "guideLanguages"),
                Includes = Texts(dto.Includes, "includes"),
                Excludes = Texts(dto.Excludes, "excludes"),
                Requirements = Texts(dto.Requirements, "requirements"),
                Pickup = dto.Pickup is null ? null : new Pickup(
                    dto.Pickup.Available ?? false,
                    dto.Pickup.PriceAmount is null ? null : Amount(dto.Pickup.PriceAmount, "pickup.priceAmount")),
            };
        }

        public CourseDetails Course(CourseV1 dto)
        {
            var intakes = new List<Intake>();
            var list = dto.Intakes ?? [];
            if (list.Count > MaxListItems)
            {
                Fail("intakes");
            }

            for (var i = 0; i < list.Count; i++)
            {
                intakes.Add(new Intake(Date(list[i]?.StartsOn, $"intakes[{i}].startsOn"), Int(list[i]?.Seats, $"intakes[{i}].seats", 1, 1000)));
            }

            if (intakes.Select(i => i.StartsOn).Distinct().Count() != intakes.Count)
            {
                Fail("intakes");
            }

            var syllabus = new List<SyllabusItem>();
            var items = dto.Syllabus ?? [];
            if (items.Count > 50)
            {
                Fail("syllabus");
            }

            for (var i = 0; i < items.Count; i++)
            {
                syllabus.Add(new SyllabusItem(Text(items[i]?.Title, $"syllabus[{i}].title"), Int(items[i]?.Minutes ?? 0, $"syllabus[{i}].minutes", 0, 600)));
            }

            return new CourseDetails
            {
                Level = Choice(dto.Level, "level", "beginner", "intermediate", "advanced", "all"),
                Language = Language(dto.Language, "language"),
                Certificate = dto.Certificate is null ? null : new Certificate(dto.Certificate.Issued ?? false, Optional(dto.Certificate.Issuer, "certificate.issuer", 100)),
                Sessions = new CourseSessions(Int(dto.Sessions?.Count, "sessions.count", 1, 200), Int(dto.Sessions?.MinutesEach, "sessions.minutesEach", 15, 600)),
                Intakes = intakes.OrderBy(i => i.StartsOn).ToList(),
                Syllabus = syllabus,
                Prerequisites = Texts(dto.Prerequisites, "prerequisites"),
                Instructor = dto.Instructor is null ? null : new Instructor(
                    Required(dto.Instructor.Name, "instructor.name", 100),
                    dto.Instructor.Bio is null ? null : Text(dto.Instructor.Bio, "instructor.bio")),
            };
        }

        public ServiceDetails Service(ServiceV1 dto)
        {
            var from = Time(dto.Availability?.From, "availability.from");
            var to = Time(dto.Availability?.To, "availability.to");
            if (to <= from)
            {
                Fail("availability.to");
            }

            var options = new List<ServiceOption>();
            var list = dto.Options ?? [];
            if (list.Count > MaxListItems)
            {
                Fail("options");
            }

            for (var i = 0; i < list.Count; i++)
            {
                options.Add(new ServiceOption(
                    Slug(list[i]?.Code, $"options[{i}].code", 30),
                    Text(list[i]?.Name, $"options[{i}].name"),
                    Amount(list[i]?.PriceAmount, $"options[{i}].priceAmount")));
            }

            if (options.Select(o => o.Code).Distinct(StringComparer.Ordinal).Count() != options.Count)
            {
                Fail("options");
            }

            ServiceArea? area = null;
            if (dto.ServiceArea is { } serviceArea)
            {
                var areas = (serviceArea.Areas ?? []).Select((a, i) => Slug(a, $"serviceArea.areas[{i}]", BookableLocation.MaxAreaCodeLength)).ToList();
                if (areas.Count > MaxListItems)
                {
                    Fail("serviceArea.areas");
                }

                area = new ServiceArea(areas, serviceArea.RadiusKm is null ? null : Int(serviceArea.RadiusKm, "serviceArea.radiusKm", 1, 200));
            }

            return new ServiceDetails
            {
                ServiceArea = area,
                Availability = new Availability(Days(dto.Availability?.Days, "availability.days", required: true), from, to),
                LeadTimeHours = Int(dto.LeadTimeHours ?? 0, "leadTimeHours", 0, 720),
                Options = options,
                Includes = Texts(dto.Includes, "includes"),
            };
        }

        private void Fail(string field) => Failed ??= field;

        private int Int(int? value, string field, int min, int max)
        {
            if (value is { } number && number >= min && number <= max)
            {
                return number;
            }

            Fail(field);
            return min;
        }

        private decimal Amount(decimal? value, string field)
        {
            if (value is { } amount && amount >= 0 && amount <= 1_000_000_000m && decimal.Round(amount, 2) == amount)
            {
                return amount;
            }

            Fail(field);
            return 0;
        }

        private string Choice(string? value, string field, params string[] allowed)
        {
            var clean = value?.Trim().ToLowerInvariant();
            if (clean is not null && allowed.Contains(clean, StringComparer.Ordinal))
            {
                return clean;
            }

            Fail(field);
            return allowed[0];
        }

        private string Required(string? value, string field, int max) => Optional(value, field, max) ?? Fallback(field);

        private string? Optional(string? value, string field, int max)
        {
            var clean = value?.Trim();
            if (string.IsNullOrEmpty(clean))
            {
                return null;
            }

            if (clean.Length > max || TextRules.HasUnsafeCharacters(clean))
            {
                Fail(field);
            }

            return clean;
        }

        private string Fallback(string field)
        {
            Fail(field);
            return string.Empty;
        }

        private string Slug(string? value, string field, int max)
        {
            var clean = value?.Trim().ToLowerInvariant();
            if (clean is not null && clean.Length <= max && Slugs.IsValid(clean))
            {
                return clean;
            }

            Fail(field);
            return string.Empty;
        }

        private LocalizedText Text(Dictionary<string, string>? values, string field)
        {
            var map = new Dictionary<LanguageCode, string>();
            foreach (var (iso, text) in values ?? new Dictionary<string, string>())
            {
                if (!LanguageCode.TryParse(iso, out var language) || text is null || text.Trim().Length > MaxTextLength)
                {
                    Fail(field);
                    continue;
                }

                map[language] = text;
            }

            var created = LocalizedText.Create(map);
            if (created.IsSuccess)
            {
                return created.Value;
            }

            Fail(field);
            return LocalizedText.Create(LanguageCode.English, "-").Value;
        }

        private List<LocalizedText> Texts(List<Dictionary<string, string>>? values, string field)
        {
            var list = values ?? [];
            if (list.Count > MaxListItems)
            {
                Fail(field);
            }

            return list.Select((v, i) => Text(v, $"{field}[{i}]")).ToList();
        }

        private LanguageCode Language(string? value, string field)
        {
            if (LanguageCode.TryParse(value, out var language))
            {
                return language;
            }

            Fail(field);
            return LanguageCode.English;
        }

        private List<LanguageCode> Languages(List<string>? values, string field)
        {
            var list = (values ?? []).Select((v, i) => Language(v, $"{field}[{i}]")).Distinct().ToList();
            if (list.Count > 10)
            {
                Fail(field);
            }

            return list;
        }

        private List<string> Days(List<string>? values, string field, bool required)
        {
            var list = (values ?? []).Select(d => d?.Trim().ToLowerInvariant() ?? string.Empty).Distinct(StringComparer.Ordinal).ToList();
            if ((required && list.Count == 0) || list.Any(d => !WeekDays.Contains(d, StringComparer.Ordinal)))
            {
                Fail(field);
            }

            return list.OrderBy(d => Array.IndexOf(WeekDays, d)).ToList();
        }

        private TimeOnly Time(string? value, string field)
        {
            if (TimeOnly.TryParseExact(value?.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            {
                return time;
            }

            Fail(field);
            return TimeOnly.MinValue;
        }

        private List<TimeOnly> Times(List<string>? values, string field, bool required)
        {
            var list = (values ?? []).Select((v, i) => Time(v, $"{field}[{i}]")).Distinct().Order().ToList();
            if ((required && list.Count == 0) || list.Count > 12)
            {
                Fail(field);
            }

            return list;
        }

        private DateOnly Date(string? value, string field)
        {
            if (DateOnly.TryParseExact(value?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                return date;
            }

            Fail(field);
            return DateOnly.MinValue;
        }
    }
}
