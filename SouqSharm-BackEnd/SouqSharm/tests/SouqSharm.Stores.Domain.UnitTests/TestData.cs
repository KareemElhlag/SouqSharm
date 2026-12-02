using SouqSharm.SharedKernel.Primitives;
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
}
