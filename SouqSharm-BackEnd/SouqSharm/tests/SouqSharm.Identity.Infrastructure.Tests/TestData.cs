using SouqSharm.Identity.Domain.Individuals;
using SouqSharm.Identity.Domain.Merchants;
using SouqSharm.Identity.Domain.ValueObjects;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Identity.Infrastructure.Tests;

internal static class TestData
{
    private static int _counter;

    public static readonly DateTimeOffset Now = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);

    /// <summary>Unique per call: tests share one database.</summary>
    public static PhoneNumber NextPhone() => PhoneNumber.Create($"+2010{Interlocked.Increment(ref _counter):D8}").Value;

    public static Email EmailOf(string value) => Email.Create(value).Value;

    /// <summary>A merchant with a phone; the email is optional (null = phone only).</summary>
    public static Merchant NewMerchant(string? email) =>
        Merchant.Register(
            email is null ? null : EmailOf(email), NextPhone(), "hash", PersonName.Create("Mona", "Hassan").Value, LanguageCode.Arabic, Now).Value;

    public static Individual NewIndividual(string email) =>
        Individual.Register(
            EmailOf(email), NextPhone(), "hash", PersonName.Create("Mona", "Hassan").Value, LanguageCode.Arabic, Now);

}
