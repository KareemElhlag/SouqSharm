using System.Globalization;
using SouqSharm.Identity.Application.Abstractions;
using SouqSharm.Identity.Application.Auth.Common;
using SouqSharm.Identity.Domain.Errors;
using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Abstractions;
using SouqSharm.SharedKernel.Messaging;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Application.Me;

/// <summary>
/// PUT /api/identity/me/profile (customers only): the whole editable profile at once. Name and language are required;
/// an empty city clears it. Email, phone and date of birth are not changed here.
/// </summary>
public sealed record UpdateMyProfileCommand(Guid UserId, string? FirstName, string? LastName, string? PreferredLanguage, string? City)
    : ICommand<MeResponse>;

internal sealed class UpdateMyProfileHandler(
    IUserRepository users,
    IIdentityUnitOfWork unitOfWork,
    ISupportedLanguages languages,
    IAuditLog audit) : ICommandHandler<UpdateMyProfileCommand, MeResponse>
{
    /// <summary>Same as the individuals.city column.</summary>
    public const int MaxCityLength = 100;

    public async Task<Result<MeResponse>> HandleAsync(UpdateMyProfileCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (await users.GetByIdAsync(new UserId(command.UserId), cancellationToken).ConfigureAwait(false) is not Individual individual)
        {
            return Result.Failure<MeResponse>(UserErrors.NotFound);
        }

        var name = PersonName.Create(command.FirstName, command.LastName);
        if (name.IsFailure)
        {
            return Result.Failure<MeResponse>(name.Error.ForField("firstName"));
        }

        if (!LanguageCode.TryParse(command.PreferredLanguage, out var language) || !languages.IsSupported(language))
        {
            return Result.Failure<MeResponse>(new Error(IdentityErrorCodes.Registration.LanguageUnsupported).ForField("preferredLanguage"));
        }

        var city = command.City?.Trim();
        if (string.IsNullOrEmpty(city))
        {
            city = null;
        }
        else if (city.Length > MaxCityLength)
        {
            return Result.Failure<MeResponse>(new Error(IdentityErrorCodes.Profile.CityInvalid, ("max", MaxCityLength.ToString(CultureInfo.InvariantCulture))).ForField("city"));
        }
        else if (TextRules.HasUnsafeCharacters(city))
        {
            return Result.Failure<MeResponse>(ValueObjectErrors.InvalidCharacters.ForField("city"));
        }

        var changed = new List<string>();
        if (individual.FirstName != name.Value.FirstName || individual.LastName != name.Value.LastName)
        {
            changed.Add("name");
        }

        if (individual.PreferredLanguage != language)
        {
            changed.Add("preferredLanguage");
        }

        if (!string.Equals(individual.City, city, StringComparison.Ordinal))
        {
            changed.Add("city");
        }

        if (changed.Count > 0)
        {
            // The date of birth is kept as it is: it is not part of this profile edit.
            individual.UpdateProfile(name.Value, individual.DateOfBirth, city);
            individual.ChangePreferredLanguage(language);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            // The account row itself is audited with old and new values ([Audited] User); this event says what was edited.
            await audit.RecordAsync(
                AuditActions.ProfileUpdated,
                nameof(User),
                individual.Id.Value.ToString(),
                new Dictionary<string, string?>(StringComparer.Ordinal) { ["fields"] = string.Join(",", changed) },
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        return MeViews.From(individual);
    }
}
