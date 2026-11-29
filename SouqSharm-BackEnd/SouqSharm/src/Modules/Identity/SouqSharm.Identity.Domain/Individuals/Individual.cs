using SouqSharm.Identity.Domain.Individuals.Events;
using SouqSharm.Identity.Domain.JobSeekers;
using SouqSharm.Identity.Domain.Users;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;

namespace SouqSharm.Identity.Domain.Individuals;

/// <summary>
/// A regular user (table identity.individuals): buys and requests services,
/// and can optionally become a job seeker. Never sells.
/// </summary>
public sealed class Individual : User
{
    public const int MaxAddresses = 10;

    private readonly List<IndividualAddress> _addresses = [];

    private Individual(UserId id, Email email, PhoneNumber phoneNumber, string passwordHash, LanguageCode language, PersonName name)
        : base(id, AccountType.Individual, email, phoneNumber, passwordHash, language)
    {
        FirstName = name.FirstName;
        LastName = name.LastName;
    }

    /// <summary>Required by EF Core.</summary>
    private Individual()
    {
        FirstName = string.Empty;
        LastName = string.Empty;
    }

    public string FirstName { get; private set; }

    public string LastName { get; private set; }

    public DateOnly? DateOfBirth { get; private set; }

    public string? City { get; private set; }

    public string? AvatarFileKey { get; private set; }

    public JobSeekerProfile? JobSeekerProfile { get; private set; }

    public bool IsJobSeeker => JobSeekerProfile is not null;

    public IReadOnlyCollection<IndividualAddress> Addresses => _addresses.AsReadOnly();

    public static Individual Register(
        Email email,
        PhoneNumber phoneNumber,
        string passwordHash,
        PersonName name,
        LanguageCode language,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(name);

        var individual = new Individual(UserId.New(), email, phoneNumber, passwordHash, language, name);
        individual.Raise(new IndividualRegistered(individual.Id, now));
        return individual;
    }

    public void UpdateProfile(PersonName name, DateOnly? dateOfBirth, string? city)
    {
        ArgumentNullException.ThrowIfNull(name);

        FirstName = name.FirstName;
        LastName = name.LastName;
        DateOfBirth = dateOfBirth;
        City = string.IsNullOrWhiteSpace(city) ? null : city.Trim();
    }

    public void ChangeAvatar(string? fileKey) =>
        AvatarFileKey = string.IsNullOrWhiteSpace(fileKey) ? null : fileKey.Trim();

    // ---------- Addresses ----------

    /// <summary>The first address becomes the default automatically.</summary>
    public Result<IndividualAddress> AddAddress(AddressDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);

        if (_addresses.Count >= MaxAddresses)
        {
            return Result.Failure<IndividualAddress>(IndividualErrors.AddressLimitReached(MaxAddresses));
        }

        var created = IndividualAddress.Create(details, isDefault: _addresses.Count == 0);
        if (created.IsSuccess)
        {
            _addresses.Add(created.Value);
        }

        return created;
    }

    public Result UpdateAddress(Guid addressId, AddressDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);

        var address = _addresses.Find(a => a.Id == addressId);
        return address is null ? IndividualErrors.AddressNotFound : address.Update(details);
    }

    public Result SetDefaultAddress(Guid addressId)
    {
        if (_addresses.TrueForAll(a => a.Id != addressId))
        {
            return IndividualErrors.AddressNotFound;
        }

        foreach (var address in _addresses)
        {
            address.SetDefault(address.Id == addressId);
        }

        return Result.Success();
    }

    /// <summary>Removing the default address makes the next one the default.</summary>
    public Result RemoveAddress(Guid addressId)
    {
        var address = _addresses.Find(a => a.Id == addressId);
        if (address is null)
        {
            return IndividualErrors.AddressNotFound;
        }

        _addresses.Remove(address);
        if (address.IsDefault && _addresses.Count > 0)
        {
            _addresses[0].SetDefault(true);
        }

        return Result.Success();
    }

    // ---------- Job seeker ----------

    public Result StartJobSeeking(JobSeekerDetails details, DateTimeOffset now)
    {
        if (JobSeekerProfile is not null)
        {
            return JobSeekerErrors.AlreadyExists;
        }

        var created = JobSeekerProfile.Create(Id, details);
        if (created.IsFailure)
        {
            return created.Error;
        }

        JobSeekerProfile = created.Value;
        Raise(new JobSeekerProfileCreated(Id, now));
        return Result.Success();
    }

    public Result UpdateJobSeekerProfile(JobSeekerDetails details) =>
        JobSeekerProfile is null ? JobSeekerErrors.NotFound : JobSeekerProfile.Update(details);
}
