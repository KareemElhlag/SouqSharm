using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.JobSeekers;
using SouqSharm.Identity.Domain.Merchants;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Identity.Domain.UnitTests;

internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);
    public static readonly Guid Staff = Guid.Parse("0197b000-0000-7000-8000-0000000000aa");

    public static Individual NewIndividual() =>
        Individual.Register(
            Email.Create("ahmed@example.com").Value,
            PhoneNumber.Create("+201001234567").Value,
            "hash",
            PersonName.Create("Ahmed", "Ali").Value,
            LanguageCode.Arabic,
            Now);

    public static Merchant NewMerchant() =>
        Merchant.Register(
            Email.Create("merchant@example.com").Value,
            PhoneNumber.Create("+201005551234").Value,
            "hash",
            PersonName.Create("Mona", "Hassan").Value,
            LanguageCode.English,
            Now).Value;

    public static AddressDetails Address(string label = "Home") =>
        new(label, "Sharm El Sheikh", "Naama Bay", "Main St", "12", 27.91, 34.33);

    public static JobSeekerDetails JobSeeker(string headline = "Hotel receptionist", int years = 3) =>
        new(headline, "Receptionist", "Bio", years, null, Availability.Immediately, null, ["Opera PMS", "English", "english"], ["ar", "en"], true);
}
