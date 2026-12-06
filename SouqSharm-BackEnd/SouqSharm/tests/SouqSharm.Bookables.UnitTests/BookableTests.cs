using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Categories;
using SouqSharm.Bookables.Domain.Details;
using SouqSharm.Bookables.Domain.Errors;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Bookables.UnitTests;

/// <summary>The Bookable aggregate: terms per kind, back to Pending, approval with translated details, archive.</summary>
public sealed class BookableTests
{
    [Fact]
    public void Create_IsPending_AndKeepsTheKindColumns()
    {
        var course = Data.Bookable(BookableKind.Course);

        Assert.Equal(ApprovalState.Pending, course.Approval.State);
        Assert.False(course.IsVisible);
        Assert.Equal(new DateOnly(2027, 2, 7), course.LastIntakeOn);
        Assert.Equal(BookableDetails.CurrentVersion, course.DetailsVersion);
        Assert.Equal("snorkeling trip", course.SearchText);
    }

    [Theory]
    [InlineData(BookableKind.Activity, PriceUnit.PerHour, DeliveryMode.OnSite, BookablesErrorCodes.Bookable.PriceUnitInvalid)]
    [InlineData(BookableKind.Activity, PriceUnit.PerPerson, DeliveryMode.Online, BookablesErrorCodes.Bookable.DeliveryModeInvalid)]
    [InlineData(BookableKind.Service, PriceUnit.PerCourse, DeliveryMode.AtCustomer, BookablesErrorCodes.Bookable.PriceUnitInvalid)]
    [InlineData(BookableKind.Course, PriceUnit.PerCourse, DeliveryMode.AtCustomer, BookablesErrorCodes.Bookable.DeliveryModeInvalid)]
    public void EachKind_HasItsPriceUnitsAndDeliveryModes(BookableKind kind, PriceUnit unit, DeliveryMode mode, string code)
    {
        var created = Bookable.Create(Data.StoreId, kind, BookableCategoryId.New(), Data.Content(), Data.Egp(100), unit, 60, mode, null, Data.Details(kind), Data.Merchant, Data.Now);

        Assert.Equal(code, created.Error.Code);
    }

    [Fact]
    public void Create_RefusesZeroPrice_BadDuration_AndDetailsOfAnotherKind()
    {
        Assert.Equal(BookablesErrorCodes.Bookable.PriceInvalid, Create(price: 0).Error.Code);
        Assert.Equal(BookablesErrorCodes.Bookable.DurationInvalid, Create(duration: 0).Error.Code);
        Assert.Equal(BookablesErrorCodes.Details.Malformed, Create(details: Data.Details(BookableKind.Course)).Error.Code);
    }

    [Fact]
    public void DetailsTexts_MustBeInTheSourceLanguage()
    {
        var russianOnly = BookableContent.Create(LanguageCode.Russian, LocalizedText.Create(LanguageCode.Russian, "Сноркелинг").Value, null, null).Value;

        var created = Bookable.Create(Data.StoreId, BookableKind.Activity, BookableCategoryId.New(), russianOnly, Data.Egp(100), PriceUnit.PerPerson, 60, DeliveryMode.OnSite, null,
            Data.Details(BookableKind.Activity), Data.Merchant, Data.Now);

        Assert.Equal(BookablesErrorCodes.Bookable.SourceLanguageMissing, created.Error.Code);
    }

    [Fact]
    public void AnyChangeTheCustomerSees_GoesBackToPending()
    {
        var bookable = Data.Bookable(BookableKind.Service, approved: true);
        Assert.True(bookable.IsVisible);

        Assert.True(bookable.Update(bookable.CategoryId, bookable.Content, Data.Egp(600), bookable.PriceUnit, bookable.DurationMinutes, bookable.DeliveryMode, null, Data.Now).IsSuccess);
        Assert.Equal(ApprovalState.Pending, bookable.Approval.State);

        Data.Approve(bookable);
        var cheaper = DetailsJson.Read(BookableKind.Service, Data.Golden("service").Replace("250", "200", StringComparison.Ordinal)).Value;
        Assert.True(bookable.ChangeDetails(cheaper, Data.Now).IsSuccess);
        Assert.Equal(ApprovalState.Pending, bookable.Approval.State);
    }

    [Fact]
    public void SameValuesAgain_DoNotResubmit()
    {
        var bookable = Data.Bookable(BookableKind.Activity, approved: true);

        var same = DetailsJson.Read(BookableKind.Activity, DetailsJson.Write(bookable.Details)).Value;

        Assert.True(bookable.ChangeDetails(same, Data.Now).IsSuccess);
        Assert.True(bookable.Update(bookable.CategoryId, bookable.Content, bookable.Price, bookable.PriceUnit, bookable.DurationMinutes, bookable.DeliveryMode, null, Data.Now).IsSuccess);
        Assert.Equal(ApprovalState.Approved, bookable.Approval.State);
    }

    [Fact]
    public void Approve_NeedsEveryLanguage_InContentAndDetails()
    {
        var bookable = Data.Bookable(BookableKind.Activity);
        var content = BookableContent.Create(LanguageCode.English, Data.All(bookable.Content.Name), Data.All(bookable.Content.Description!),
            bookable.Content.Highlights.Select(Data.All).ToList()).Value;

        var untranslatedDetails = bookable.Approve(content, null, LanguageCode.Defaults, Data.Staff, Data.Now);

        Assert.Equal(BookablesErrorCodes.Bookable.TranslationMissing, untranslatedDetails.Error.Code);
        Assert.Equal("ru", untranslatedDetails.Error.Parameters["language"]);
        Data.Approve(bookable);
        Assert.True(bookable.IsVisible);
        Assert.True(((ActivityDetails)bookable.Details).Includes[0].Has(LanguageCode.Russian));
    }

    [Fact]
    public void Approve_CannotChangeAnythingButTexts()
    {
        var bookable = Data.Bookable(BookableKind.Service);
        var content = BookableContent.Create(LanguageCode.English, Data.All(bookable.Content.Name), Data.All(bookable.Content.Description!),
            bookable.Content.Highlights.Select(Data.All).ToList()).Value;
        var cheaper = DetailsJson.Read(BookableKind.Service, Data.Translated(Data.Golden("service")).Replace("250", "1", StringComparison.Ordinal)).Value;

        Assert.Equal(BookablesErrorCodes.Details.Changed, bookable.Approve(content, cheaper, LanguageCode.Defaults, Data.Staff, Data.Now).Error.Code);
    }

    [Fact]
    public void Archive_HidesAndLocks_Unarchive_WaitsForTheTeam()
    {
        var bookable = Data.Bookable(BookableKind.Course, approved: true);

        Assert.True(bookable.Archive(Data.Now).IsSuccess);
        Assert.False(bookable.IsVisible);
        Assert.Equal(BookablesErrorCodes.Bookable.Archived, bookable.ChangeDetails(bookable.Details, Data.Now).Error.Code);
        Assert.True(bookable.Unarchive(Data.Now).IsSuccess);
        Assert.Equal(ApprovalState.Pending, bookable.Approval.State);
        Assert.Equal(BookablesErrorCodes.Bookable.NotArchived, bookable.Unarchive(Data.Now).Error.Code);
    }

    [Fact]
    public void Media_UpTo20_And360NeedsTheStoreFlag()
    {
        var bookable = Data.Bookable(BookableKind.Activity);
        var panorama = MediaItem.Create("bookable-media/2026/12/p.webp", MediaKind.Panorama360, 0).Value;

        Assert.Equal(BookablesErrorCodes.Media.Panorama360NotAllowed, bookable.AddMedia(panorama, storeAllows360Media: false, Data.Now).Error.Code);
        for (var i = 0; i < Bookable.MaxMedia; i++)
        {
            Assert.True(bookable.AddMedia(MediaItem.Create($"bookable-media/2026/12/{i}.webp", MediaKind.Image, i).Value, false, Data.Now).IsSuccess);
        }

        Assert.Equal(BookablesErrorCodes.Media.TooMany, bookable.AddMedia(MediaItem.Create("bookable-media/x.webp", MediaKind.Image, 0).Value, false, Data.Now).Error.Code);
        Assert.Equal(BookablesErrorCodes.Media.NotFound, bookable.RemoveMedia("nope", Data.Now).Error.Code);
    }

    [Fact]
    public void Category_BelongsToOneKind()
    {
        var parent = BookableCategory.Create(BookableKind.Activity, "diving", Data.Text("Diving"), null, Data.Now).Value;

        Assert.Equal(BookablesErrorCodes.Category.KindMismatch, BookableCategory.Create(BookableKind.Course, "padi", Data.Text("PADI"), parent, Data.Now).Error.Code);
        Assert.Equal(BookablesErrorCodes.Category.SlugInvalid, BookableCategory.Create(BookableKind.Course, "-x", Data.Text("X"), null, Data.Now).Error.Code);
        Assert.True(BookableCategory.Create(BookableKind.Activity, "night-diving", Data.Text("Night"), parent, Data.Now).IsSuccess);
    }

    [Fact]
    public void Location_ChecksCoordinatesAndArea()
    {
        Assert.True(BookableLocation.Create(27.9158m, 34.3299m, "Sharm-Naama").IsSuccess);
        Assert.Equal("sharm-naama", BookableLocation.Create(27.9158m, 34.3299m, " Sharm-Naama ").Value.AreaCode);
        Assert.Equal(BookablesErrorCodes.Bookable.LocationInvalid, BookableLocation.Create(95m, 34m, null).Error.Code);
        Assert.Equal(BookablesErrorCodes.Bookable.LocationInvalid, BookableLocation.Create(27m, 34m, "naama bay").Error.Code);
    }

    private static Result<Bookable> Create(decimal price = 100, int? duration = 60, BookableDetails? details = null) =>
        Bookable.Create(Data.StoreId, BookableKind.Activity, BookableCategoryId.New(), Data.Content(), Data.Egp(price), PriceUnit.PerPerson, duration, DeliveryMode.OnSite, null,
            details ?? Data.Details(BookableKind.Activity), Data.Merchant, Data.Now);
}
