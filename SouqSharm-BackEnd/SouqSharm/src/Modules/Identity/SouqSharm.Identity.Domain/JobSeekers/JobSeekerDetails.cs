using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Identity.Domain.JobSeekers;

/// <summary>Input for creating or updating a job seeker profile.</summary>
public sealed record JobSeekerDetails(
    string Headline,
    string? CurrentJobTitle,
    string? Bio,
    int YearsOfExperience,
    Money? ExpectedSalary,
    Availability Availability,
    string? ResumeFileKey,
    IReadOnlyList<string> Skills,
    IReadOnlyList<string> Languages,
    bool IsVisibleToEmployers);
