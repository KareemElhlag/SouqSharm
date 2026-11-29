using System.Globalization;
using SouqSharm.Identity.Domain.Errors;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.JobSeekers;

public static class JobSeekerErrors
{
    public static readonly Error AlreadyExists = new(IdentityErrorCodes.JobSeeker.AlreadyExists);
    public static readonly Error NotFound = new(IdentityErrorCodes.JobSeeker.NotFound);
    public static readonly Error HeadlineRequired = new(IdentityErrorCodes.JobSeeker.HeadlineRequired);

    public static Error InvalidExperience(int max) =>
        new(IdentityErrorCodes.JobSeeker.InvalidExperience, ("max", max.ToString(CultureInfo.InvariantCulture)));

    public static Error TooManySkills(int max) =>
        new(IdentityErrorCodes.JobSeeker.TooManySkills, ("max", max.ToString(CultureInfo.InvariantCulture)));
}
