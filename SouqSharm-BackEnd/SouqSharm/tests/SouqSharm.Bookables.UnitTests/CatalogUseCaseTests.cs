using SouqSharm.Bookables.Application.Catalog;
using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Errors;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedKernel.Domain;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.Stores.Contracts;

namespace SouqSharm.Bookables.UnitTests;

/// <summary>Merchant, team and public use cases (plan sections 3 and 7).</summary>
public sealed class CatalogUseCaseTests
{
    private readonly FakeStores _stores = new();
    private readonly FakeBookables _bookables = new();
    private readonly FakeCategories _categories = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeClock _clock = new();

    [Fact]
    public async Task Create_NeedsTheCapabilityOfTheKind()
    {
        _stores.Items.Add(Data.Store(PublishCapabilities.Activities));
        var courses = _categories.Add(BookableKind.Course, "padi");
        var activities = _categories.Add(BookableKind.Activity, "diving");

        var refused = await Create("courses", courses.Id.Value, Data.Golden("course"));
        var created = await Create("activities", activities.Id.Value, Data.Golden("activity"));

        Assert.Equal(BookablesErrorCodes.Capability.NotAllowed, refused.Error.Code);
        Assert.True(created.IsSuccess, created.IsFailure ? created.Error.Code : null);
        Assert.Equal(BookableKind.Activity, Assert.Single(_bookables.Items).Kind);
    }

    [Fact]
    public async Task Create_RefusesACategoryOfAnotherKind_BadDetails_AndASuspendedStore()
    {
        _stores.Items.Add(Data.Store(PublishCapabilities.Activities | PublishCapabilities.Services));
        var services = _categories.Add(BookableKind.Service, "cleaning");
        var activities = _categories.Add(BookableKind.Activity, "diving");

        var wrongCategory = await Create("activities", services.Id.Value, Data.Golden("activity"));
        var badDetails = await Create("activities", activities.Id.Value, "{\"capacity\":{\"maxPeople\":0}}");

        Assert.Equal((BookablesErrorCodes.Category.KindMismatch, "categoryId"), (wrongCategory.Error.Code, wrongCategory.Error.Field));
        Assert.Equal((BookablesErrorCodes.Details.FieldInvalid, "details"), (badDetails.Error.Code, badDetails.Error.Field));

        _stores.Items[0] = _stores.Items[0] with { State = StoreState.Suspended };
        Assert.Equal(BookablesErrorCodes.Capability.NotAllowed, (await Create("activities", activities.Id.Value, Data.Golden("activity"))).Error.Code);
    }

    [Fact]
    public async Task AnotherStoresItem_OrAnotherKind_IsNotFound()
    {
        _stores.Items.Add(Data.Store(PublishCapabilities.Activities));
        var mine = Data.Bookable(BookableKind.Activity);
        var theirs = Data.Bookable(BookableKind.Activity, storeId: Guid.NewGuid());
        _bookables.Add(mine);
        _bookables.Add(theirs);
        var archive = new ArchiveBookableHandler(_stores, _bookables, _unitOfWork, _clock);

        var other = await archive.HandleAsync(new ArchiveBookableCommand(Data.Merchant, "activities", theirs.Id.Value), CancellationToken.None);
        var wrongKind = await archive.HandleAsync(new ArchiveBookableCommand(Data.Merchant, "courses", mine.Id.Value), CancellationToken.None);
        var done = await archive.HandleAsync(new ArchiveBookableCommand(Data.Merchant, "activities", mine.Id.Value), CancellationToken.None);

        Assert.Equal(BookablesErrorCodes.Bookable.NotFound, other.Error.Code);
        Assert.Equal(BookablesErrorCodes.Bookable.NotFound, wrongKind.Error.Code);
        Assert.True(done.IsSuccess);
        Assert.True(mine.IsArchived);
    }

    [Fact]
    public async Task ChangeDetails_WithAFieldInAnUnofferedLanguage_IsRefused()
    {
        _stores.Items.Add(Data.Store(PublishCapabilities.Services));
        var service = Data.Bookable(BookableKind.Service);
        _bookables.Add(service);
        var handler = new ChangeBookableDetailsHandler(_stores, _bookables, _unitOfWork, _clock, SupportedLanguages.Default);
        var french = Data.Golden("service").Replace("\"en\": \"Supplies\"", "\"en\": \"Supplies\", \"fr\": \"Fournitures\"", StringComparison.Ordinal);

        var result = await handler.HandleAsync(new ChangeBookableDetailsCommand(Data.Merchant, "services", service.Id.Value, french), CancellationToken.None);

        Assert.Equal(BookablesErrorCodes.Bookable.LanguageUnsupported, result.Error.Code);
    }

    [Fact]
    public async Task Media_IsClaimedForBookables_AndReleasedWhenRemoved()
    {
        _stores.Items.Add(Data.Store(PublishCapabilities.Activities));
        var activity = Data.Bookable(BookableKind.Activity);
        _bookables.Add(activity);
        var files = new FakeFiles();
        const string Key = "bookable-media/2026/12/a.webp";
        files.Uploads[Key] = Data.Merchant;

        var added = await new AddBookableMediaHandler(_stores, _bookables, _unitOfWork, files, _clock)
            .HandleAsync(new AddBookableMediaCommand(Data.Merchant, "activities", activity.Id.Value, Key, "image", 0), CancellationToken.None);
        var removed = await new RemoveBookableMediaHandler(_stores, _bookables, _unitOfWork, files, _clock)
            .HandleAsync(new RemoveBookableMediaCommand(Data.Merchant, "activities", activity.Id.Value, Key), CancellationToken.None);

        Assert.True(added.IsSuccess);
        Assert.True(removed.IsSuccess);
        Assert.Equal([Key], files.Claimed);
        Assert.Equal([Key], files.Released);
    }

    [Fact]
    public async Task TeamApproval_IsGuardedByTheVersion_AndTakesTranslatedDetails()
    {
        var course = Data.Bookable(BookableKind.Course);
        _bookables.Add(course);
        var handler = new ApproveBookableHandler(_bookables, _unitOfWork, _clock, SupportedLanguages.Default);
        var names = new Dictionary<string, string> { ["ar"] = "رحلة", ["en"] = "Trip", ["ru"] = "Поездка" };
        var descriptions = new Dictionary<string, string> { ["ar"] = "و", ["en"] = "d", ["ru"] = "о" };
        IReadOnlyList<IReadOnlyDictionary<string, string>> highlights = [new Dictionary<string, string> { ["ar"] = "غداء", ["en"] = "Lunch", ["ru"] = "Обед" }];
        var details = Data.Translated(Data.Golden("course").Replace("\"en\": \"Instructor since 2015\"", "\"en\": \"Instructor since 2015\", \"ar\": \"مدرب\"", StringComparison.Ordinal));

        var stale = await handler.HandleAsync(new ApproveBookableCommand(course.Id.Value, 7, names, descriptions, highlights, details, Data.Staff), CancellationToken.None);
        var approved = await handler.HandleAsync(new ApproveBookableCommand(course.Id.Value, course.Version, names, descriptions, highlights, details, Data.Staff), CancellationToken.None);

        Assert.Equal(BookablesErrorCodes.Bookable.StaleVersion, stale.Error.Code);
        Assert.True(approved.IsSuccess, approved.IsFailure ? approved.Error.Code + " " + string.Join(",", approved.Error.Parameters.Values) : null);
        Assert.Equal(ApprovalState.Approved, course.Approval.State);
    }

    [Fact]
    public async Task Browse_AsksStoresForTheKindsCapability_AndFiltersStartDatesOnlyForCourses()
    {
        var queries = new FakeQueries();
        var selling = new FakeSellingIndex(Guid.NewGuid());
        var handler = new BrowseBookablesHandler(queries, _categories, selling, new FakeFiles());

        await handler.HandleAsync(new BrowseBookablesQuery("services", null, null, " Clean ", null, null, null, "AtCustomer", "Sharm-Naama", new DateOnly(2027, 1, 1), "price"), CancellationToken.None);

        Assert.Equal(PublishCapabilities.Services, selling.Asked);
        Assert.Equal((BookableKind.Service, "clean", DeliveryMode.AtCustomer, "sharm-naama", (DateOnly?)null), (queries.LastFilter!.Kind, queries.LastFilter.Search, queries.LastFilter.DeliveryMode, queries.LastFilter.AreaCode, queries.LastFilter.StartsFrom));
        Assert.Single(queries.LastFilter.ExcludedStoreIds!);
    }

    [Fact]
    public async Task PublicItem_NeedsAVisibleItem_InAStoreThatCanPublishIt()
    {
        var activity = Data.Bookable(BookableKind.Activity, approved: true);
        _bookables.Add(activity);
        _stores.Items.Add(Data.Store(PublishCapabilities.Services));
        var handler = new GetPublicBookableHandler(_bookables, _stores, new FakeFiles());

        var hidden = await handler.HandleAsync(new GetPublicBookableQuery("activities", activity.Id.Value), CancellationToken.None);
        _stores.Items[0] = Data.Store(PublishCapabilities.Activities);
        var shown = await handler.HandleAsync(new GetPublicBookableQuery("activities", activity.Id.Value), CancellationToken.None);
        var wrongKind = await handler.HandleAsync(new GetPublicBookableQuery("courses", activity.Id.Value), CancellationToken.None);

        Assert.Equal(BookablesErrorCodes.Bookable.NotFound, hidden.Error.Code);
        Assert.True(shown.IsSuccess);
        Assert.Equal("activity", shown.Value.Kind);
        Assert.Equal(12, shown.Value.Details.GetProperty("capacity").GetProperty("maxPeople").GetInt32());
        Assert.Equal(BookablesErrorCodes.Bookable.NotFound, wrongKind.Error.Code);
    }

    private Task<Result<Guid>> Create(string kind, Guid categoryId, string details)
    {
        var (unit, mode) = kind switch
        {
            "activities" => ("PerPerson", "OnSite"),
            "courses" => ("PerCourse", "Online"),
            _ => ("PerHour", "AtCustomer"),
        };

        var handler = new CreateBookableHandler(_stores, _bookables, _categories, _unitOfWork, _clock, SupportedLanguages.Default);
        return handler.HandleAsync(
            new CreateBookableCommand(Data.Merchant, kind, categoryId, "en", "Snorkeling", "Boat trip", ["Lunch"], 450, unit, 240, mode, 27.9158m, 34.3299m, "sharm-naama", details),
            CancellationToken.None);
    }
}
