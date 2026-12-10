using FluentValidation.Results;
using SouqSharm.Bookables.Application.Bookings;
using SouqSharm.Bookables.Application.Catalog;
using SouqSharm.Bookables.Application.Categories;
using SouqSharm.Bookables.Application.Validation;
using SouqSharm.Bookables.Domain.Errors;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Bookables.UnitTests;

public sealed class BookablesValidatorTests
{
    private static readonly ISupportedLanguages Languages = SupportedLanguages.Default;

    private static string[] Codes(ValidationResult result) => result.Errors.Select(e => e.ErrorCode).ToArray();

    private static Dictionary<string, string> Names(string text = "Dive") => new() { ["en"] = text };

    [Fact]
    public void RequestBooking_ChecksKeyDateTimePeopleAndNotes()
    {
        var validator = new RequestBookingCommandValidator();
        var invalid = validator.Validate(new RequestBookingCommand(Guid.NewGuid(), "", Guid.NewGuid(), null, "9am", 0, null, new string('x', 1001)));
        Assert.Contains(BookablesErrorCodes.Booking.KeyRequired, Codes(invalid));
        Assert.Contains(BookablesErrorCodes.Booking.DateInvalid, Codes(invalid));
        Assert.Contains(BookablesErrorCodes.Booking.PeopleInvalid, Codes(invalid));
        Assert.Contains(BookablesErrorCodes.Booking.NotesTooLong, Codes(invalid));
        Assert.True(validator.Validate(new RequestBookingCommand(Guid.NewGuid(), "booking-1", Guid.NewGuid(),
            new DateOnly(2026, 12, 20), "09:30", 2, null, null)).IsValid);
    }

    [Fact]
    public void BookingStatus_ChecksReasonKnownStatusAndCancellationNote()
    {
        Assert.Contains(BookablesErrorCodes.Booking.ReasonRequired,
            Codes(new CancelMyBookingCommandValidator().Validate(new CancelMyBookingCommand(Guid.NewGuid(), Guid.NewGuid(), ""))));
        var validator = new ChangeBookingStatusCommandValidator();
        Assert.Contains(BookablesErrorCodes.Booking.InvalidTransition,
            Codes(validator.Validate(new ChangeBookingStatusCommand(Guid.NewGuid(), "Requested", null, Guid.NewGuid()))));
        Assert.Contains(BookablesErrorCodes.Booking.ReasonRequired,
            Codes(validator.Validate(new ChangeBookingStatusCommand(Guid.NewGuid(), "Cancelled", null, Guid.NewGuid()))));
        Assert.True(validator.Validate(new ChangeBookingStatusCommand(Guid.NewGuid(), "Confirmed", null, Guid.NewGuid())).IsValid);
    }

    [Fact]
    public void CreateAndUpdateBookable_CheckTermsForTheKind()
    {
        var create = new CreateBookableCommandValidator(Languages);
        var invalid = create.Validate(new CreateBookableCommand(Guid.NewGuid(), "activities", Guid.NewGuid(), "xx", "",
            new string('x', 5001), [new string('x', 201)], 0, "PerHour", 0, "Online", 91, 34, null, null));
        Assert.Contains(BookablesErrorCodes.Bookable.LanguageUnsupported, Codes(invalid));
        Assert.Contains(BookablesErrorCodes.Bookable.NameInvalid, Codes(invalid));
        Assert.Contains(BookablesErrorCodes.Bookable.DescriptionTooLong, Codes(invalid));
        Assert.Contains(BookablesErrorCodes.Bookable.HighlightInvalid, Codes(invalid));
        Assert.Contains(BookablesErrorCodes.Bookable.PriceInvalid, Codes(invalid));
        Assert.Contains(BookablesErrorCodes.Bookable.PriceUnitInvalid, Codes(invalid));
        Assert.Contains(BookablesErrorCodes.Bookable.DurationInvalid, Codes(invalid));
        Assert.Contains(BookablesErrorCodes.Bookable.DeliveryModeInvalid, Codes(invalid));
        Assert.Contains(BookablesErrorCodes.Bookable.LocationInvalid, Codes(invalid));
        Assert.True(create.Validate(new CreateBookableCommand(Guid.NewGuid(), "activities", Guid.NewGuid(), "en", "Dive",
            null, ["boat"], 100, "PerPerson", 120, "OnSite", 27.9m, 34.3m, "naama", null)).IsValid);
        Assert.Contains(BookablesErrorCodes.Bookable.KindInvalid,
            Codes(new UpdateBookableCommandValidator().Validate(new UpdateBookableCommand(Guid.NewGuid(), "tours", Guid.NewGuid(), Guid.NewGuid(),
                "Dive", null, null, 100, "PerPerson", null, "OnSite", null, null, null))));
    }

    [Fact]
    public void KindCarryingMessages_RejectUnknownKinds()
    {
        Assert.Contains(BookablesErrorCodes.Bookable.KindInvalid,
            Codes(new ChangeBookableDetailsCommandValidator().Validate(new ChangeBookableDetailsCommand(Guid.NewGuid(), "tours", Guid.NewGuid(), null))));
        Assert.Contains(SharedKernelErrorCodes.Media.KeyInvalid,
            Codes(new AddBookableMediaCommandValidator().Validate(new AddBookableMediaCommand(Guid.NewGuid(), "activities", Guid.NewGuid(), "", null, -1))));
        Assert.Contains(BookablesErrorCodes.Bookable.KindInvalid,
            Codes(new RemoveBookableMediaCommandValidator().Validate(new RemoveBookableMediaCommand(Guid.NewGuid(), "tours", Guid.NewGuid(), "key-1"))));
        Assert.Contains(BookablesErrorCodes.Bookable.KindInvalid,
            Codes(new ArchiveBookableCommandValidator().Validate(new ArchiveBookableCommand(Guid.NewGuid(), "tours", Guid.NewGuid()))));
        Assert.Contains(BookablesErrorCodes.Bookable.KindInvalid,
            Codes(new UnarchiveBookableCommandValidator().Validate(new UnarchiveBookableCommand(Guid.NewGuid(), "tours", Guid.NewGuid()))));
        Assert.Contains(BookablesErrorCodes.Bookable.KindInvalid,
            Codes(new GetMyBookableQueryValidator().Validate(new GetMyBookableQuery(Guid.NewGuid(), "tours", Guid.NewGuid()))));
        Assert.Contains(BookablesErrorCodes.Bookable.KindInvalid,
            Codes(new ListMyBookablesQueryValidator().Validate(new ListMyBookablesQuery(Guid.NewGuid(), "tours", null))));
        Assert.True(new ListPendingBookablesQueryValidator().Validate(new ListPendingBookablesQuery(null)).IsValid);
        Assert.Contains(BookablesErrorCodes.Bookable.KindInvalid,
            Codes(new ListPendingBookablesQueryValidator().Validate(new ListPendingBookablesQuery("tours"))));
        Assert.Contains(SharedKernelErrorCodes.Validation.Invalid,
            Codes(new ListAllBookablesQueryValidator().Validate(new ListAllBookablesQuery(null, "gone", null, null))));
        Assert.Contains(BookablesErrorCodes.Bookable.KindInvalid,
            Codes(new GetPublicBookableQueryValidator().Validate(new GetPublicBookableQuery("tours", Guid.NewGuid()))));
    }

    [Fact]
    public void ApprovalBrowseAndCategories_CheckShape()
    {
        var approve = new ApproveBookableCommandValidator(Languages);
        Assert.Contains(BookablesErrorCodes.Bookable.NameInvalid,
            Codes(approve.Validate(new ApproveBookableCommand(Guid.NewGuid(), 1,
                new Dictionary<string, string> { ["en"] = new string('x', 201) }, null, null, null, Guid.NewGuid()))));
        Assert.True(approve.Validate(new ApproveBookableCommand(Guid.NewGuid(), 1, Names(), null, [Names("boat")], null, Guid.NewGuid())).IsValid);
        Assert.Contains(SharedKernelErrorCodes.Approval.ReasonRequired,
            Codes(new RejectBookableCommandValidator().Validate(new RejectBookableCommand(Guid.NewGuid(), 1, "", Guid.NewGuid()))));
        var browse = new BrowseBookablesQueryValidator();
        Assert.Contains(BookablesErrorCodes.Bookable.DeliveryModeInvalid,
            Codes(browse.Validate(new BrowseBookablesQuery("activities", null, null, null, null, null, null, "teleport", null, null, null))));
        Assert.True(browse.Validate(new BrowseBookablesQuery("activities", null, null, null, null, null, null, null, null, null, null)).IsValid);
        var category = new CreateBookableCategoryCommandValidator(Languages);
        Assert.Contains(BookablesErrorCodes.Category.SlugInvalid,
            Codes(category.Validate(new CreateBookableCategoryCommand("activities", "Bad Slug!", Names(), null))));
        Assert.True(category.Validate(new CreateBookableCategoryCommand("activities", "diving", Names(), null)).IsValid);
        Assert.Contains(SharedKernelErrorCodes.LocalizedText.Empty,
            Codes(new UpdateBookableCategoryCommandValidator(Languages).Validate(new UpdateBookableCategoryCommand(Guid.NewGuid(), new Dictionary<string, string>(), true))));
        Assert.Contains(BookablesErrorCodes.Bookable.KindInvalid,
            Codes(new ListBookableCategoriesQueryValidator().Validate(new ListBookableCategoriesQuery("tours", false))));
    }
}
