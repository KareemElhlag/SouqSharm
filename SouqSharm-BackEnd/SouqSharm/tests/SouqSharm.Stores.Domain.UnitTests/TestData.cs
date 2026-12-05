using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.Stores.Domain.Categories;
using SouqSharm.Stores.Domain.Stores;

namespace SouqSharm.Stores.Domain.UnitTests;

internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
    public static readonly Guid Staff = Guid.Parse("0197b000-0000-7000-8000-000000000001");
    public static readonly Guid Merchant = Guid.Parse("0197b000-0000-7000-8000-000000000002");

    public static LocalizedText Text(string arabic) => LocalizedText.Create(LanguageCode.Arabic, arabic).Value;

    public static LocalizedText AllLanguages(string text) => LocalizedText.Create(new Dictionary<LanguageCode, string>
    {
        [LanguageCode.Arabic] = text + " ar",
        [LanguageCode.English] = text + " en",
        [LanguageCode.Russian] = text + " ru",
    }).Value;

    public static StoreCategory Restaurants() =>
        StoreCategory.Create("restaurant", Text("مطاعم"), allowsDirectContact: false, StoreCapabilities.Restaurants | StoreCapabilities.Products).Value;

    public static StoreCategory Hospitals() =>
        StoreCategory.Create("hospital", Text("مستشفيات"), allowsDirectContact: true, StoreCapabilities.Services).Value;

    public static StoreNumber Number(long value = 100_001) => StoreNumber.From(value).Value;

    public static StoreProfile ArabicProfile(string name = "مطعم البحر") =>
        StoreProfile.Create(LanguageCode.Arabic, Text(name), description: null).Value;

    public static StoreProfile FullProfile(string name = "Sea") =>
        StoreProfile.Create(LanguageCode.Arabic, AllLanguages(name), AllLanguages(name + " desc")).Value;

    /// <summary>A draft store in <paramref name="category"/> (restaurants by default), first profile still waiting.</summary>
    public static Store Draft(StoreCategory? category = null) =>
        Store.Create(Number(), category ?? Restaurants(), Currency.EGP, ArabicProfile(), Staff, Now).Value;

    /// <summary>An active store: profile approved, merchant linked as owner, events cleared.</summary>
    public static Store Active(StoreCategory? category = null)
    {
        var store = Draft(category);
        store.ApproveProfileEdit(store.PendingProfileEdit!.Id, FullProfile(), LanguageCode.Defaults, Staff, Now).ThrowIfFailed();
        store.LinkOwner(Merchant, Staff, Now).ThrowIfFailed();
        store.Activate(Staff, Now).ThrowIfFailed();
        store.ClearDomainEvents();
        return store;
    }

    internal static void ThrowIfFailed(this Result result)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException(result.Error.Code);
        }
    }
}
