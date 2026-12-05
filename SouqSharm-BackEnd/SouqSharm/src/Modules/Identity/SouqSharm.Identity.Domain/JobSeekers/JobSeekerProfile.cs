using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.JobSeekers;

/// <summary>
/// Optional add-on of an <see cref="Individuals.Individual"/> (table identity.job_seeker_profiles).
/// Its id is the individual's id (1:1). Stores never have one.
/// </summary>
public sealed class JobSeekerProfile : Entity<UserId>
{
    public const int MaxHeadlineLength = 150;
    public const int MaxYearsOfExperience = 60;
    public const int MaxSkills = 50;

    private List<string> _skills = [];
    private List<string> _languages = [];

    private JobSeekerProfile(UserId individualId)
        : base(individualId)
    {
        Headline = string.Empty;
    }

    /// <summary>Required by EF Core.</summary>
    private JobSeekerProfile()
    {
        Headline = string.Empty;
    }

    public string Headline { get; private set; }

    public string? CurrentJobTitle { get; private set; }

    public string? Bio { get; private set; }

    public int YearsOfExperience { get; private set; }

    public Money? ExpectedSalary { get; private set; }

    public Availability Availability { get; private set; }

    /// <summary>Key returned by the object storage (IObjectStorage) — never a path or URL.</summary>
    public string? ResumeFileKey { get; private set; }

    public bool IsVisibleToEmployers { get; private set; }

    public IReadOnlyList<string> Skills => _skills.AsReadOnly();

    public IReadOnlyList<string> Languages => _languages.AsReadOnly();

    internal static Result<JobSeekerProfile> Create(UserId individualId, JobSeekerDetails details)
    {
        var profile = new JobSeekerProfile(individualId);
        var applied = profile.Update(details);
        return applied.IsSuccess ? profile : Result.Failure<JobSeekerProfile>(applied.Error);
    }

    internal Result Update(JobSeekerDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);

        if (string.IsNullOrWhiteSpace(details.Headline) || details.Headline.Trim().Length > MaxHeadlineLength)
        {
            return JobSeekerErrors.HeadlineRequired;
        }

        if (details.YearsOfExperience is < 0 or > MaxYearsOfExperience)
        {
            return JobSeekerErrors.InvalidExperience(MaxYearsOfExperience);
        }

        var skills = Clean(details.Skills);
        if (skills.Count > MaxSkills)
        {
            return JobSeekerErrors.TooManySkills(MaxSkills);
        }

        Headline = details.Headline.Trim();
        CurrentJobTitle = Trimmed(details.CurrentJobTitle);
        Bio = Trimmed(details.Bio);
        YearsOfExperience = details.YearsOfExperience;
        ExpectedSalary = details.ExpectedSalary;
        Availability = details.Availability;
        ResumeFileKey = Trimmed(details.ResumeFileKey);
        IsVisibleToEmployers = details.IsVisibleToEmployers;
        _skills = skills;
        _languages = Clean(details.Languages);
        return Result.Success();
    }

    private static List<string> Clean(IReadOnlyList<string>? values) =>
        (values ?? [])
            .Select(v => v?.Trim() ?? string.Empty)
            .Where(v => v.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
