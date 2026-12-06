using System.Reflection;
using SouqSharm.Bookables.Domain.Catalog;
using SouqSharm.Bookables.Domain.Details;
using SouqSharm.Bookables.Domain.Errors;
using SouqSharm.SharedKernel.Errors;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Bookables.UnitTests;

/// <summary>Plan section 5: typed, strict, versioned details. The golden files are the v1 contract.</summary>
public sealed class DetailsJsonTests
{
    [Theory]
    [InlineData(BookableKind.Activity)]
    [InlineData(BookableKind.Course)]
    [InlineData(BookableKind.Service)]
    public void GoldenV1_IsRead_AndWrittenBackTheSame(BookableKind kind)
    {
        var first = DetailsJson.Read(kind, Data.Golden(kind.ToString().ToLowerInvariant()));

        Assert.True(first.IsSuccess, first.IsFailure ? first.Error.Code + " " + string.Join(",", first.Error.Parameters.Values) : null);
        Assert.Equal(kind, first.Value.Kind);
        var written = DetailsJson.Write(first.Value);
        Assert.Contains("\"v\":1", written, StringComparison.Ordinal);
        Assert.Equal(written, DetailsJson.Write(DetailsJson.Read(kind, written).Value));
    }

    [Fact]
    public void Golden_ValuesLandInTheTypes()
    {
        var activity = (ActivityDetails)Data.Details(BookableKind.Activity);
        var course = (CourseDetails)Data.Details(BookableKind.Course);
        var service = (ServiceDetails)Data.Details(BookableKind.Service);

        Assert.Equal((2, 12), (activity.Capacity.MinPeople, activity.Capacity.MaxPeople));
        Assert.Equal(["sat", "mon", "wed"], activity.Schedule.Days);
        Assert.Equal([new TimeOnly(9, 0), new TimeOnly(14, 0)], activity.Schedule.StartTimes);
        Assert.Equal(100m, activity.Pickup!.PriceAmount);
        Assert.Equal(new DateOnly(2027, 2, 7), course.LastIntakeOn);
        Assert.Equal(LanguageCode.English, course.Language);
        Assert.Equal(["deep", "windows"], service.Options.Select(o => o.Code));
        Assert.Equal(new TimeOnly(22, 0), service.Availability.To);
    }

    [Fact]
    public void MissingVersion_MeansTheCurrentOne_AndAFutureVersionIsRefused()
    {
        var withoutV = Data.Golden("service").Replace("\"v\": 1,", string.Empty, StringComparison.Ordinal);

        Assert.True(DetailsJson.Read(BookableKind.Service, withoutV).IsSuccess);
        var future = DetailsJson.Read(BookableKind.Service, Data.Golden("service").Replace("\"v\": 1", "\"v\": 2", StringComparison.Ordinal));
        Assert.Equal(BookablesErrorCodes.Details.VersionUnsupported, future.Error.Code);
        Assert.Equal("2", future.Error.Parameters["version"]);
    }

    [Theory]
    [InlineData("{\"v\":1,\"availability\":{\"days\":[\"sat\"],\"from\":\"10:00\",\"to\":\"22:00\"},\"color\":\"red\"}", "color")]
    [InlineData("{\"availability\":{\"days\":[\"sat\"],\"from\":\"22:00\",\"to\":\"10:00\"}}", "availability.to")]
    [InlineData("{\"availability\":{\"days\":[\"someday\"],\"from\":\"10:00\",\"to\":\"22:00\"}}", "availability.days")]
    [InlineData("{\"availability\":{\"days\":[\"sat\"],\"from\":\"10:00\",\"to\":\"22:00\"},\"options\":[{\"code\":\"x\",\"name\":{\"en\":\"X\"},\"priceAmount\":-1}]}", "options[0].priceAmount")]
    [InlineData("{\"availability\":{\"days\":[\"sat\"],\"from\":\"10:00\",\"to\":\"22:00\"},\"leadTimeHours\":\"soon\"}", "leadTimeHours")]
    public void InvalidService_NamesTheField(string json, string field)
    {
        var result = DetailsJson.Read(BookableKind.Service, json);

        Assert.Equal(BookablesErrorCodes.Details.FieldInvalid, result.Error.Code);
        Assert.Equal(field, result.Error.Parameters["field"]);
    }

    [Theory]
    [InlineData("{\"schedule\":{\"type\":\"weekly\",\"days\":[],\"startTimes\":[\"09:00\"]},\"capacity\":{\"maxPeople\":5}}", "schedule.days")]
    [InlineData("{\"schedule\":{\"type\":\"daily\",\"startTimes\":[\"9am\"]},\"capacity\":{\"maxPeople\":5}}", "schedule.startTimes[0]")]
    [InlineData("{\"schedule\":{\"type\":\"on_request\"},\"capacity\":{\"minPeople\":6,\"maxPeople\":5}}", "capacity.maxPeople")]
    [InlineData("{\"schedule\":{\"type\":\"on_request\"},\"capacity\":{\"maxPeople\":5},\"includes\":[{\"x1\":\"?\"}]}", "includes[0]")]
    public void InvalidActivity_NamesTheField(string json, string field)
    {
        var result = DetailsJson.Read(BookableKind.Activity, json);

        Assert.Equal(BookablesErrorCodes.Details.FieldInvalid, result.Error.Code);
        Assert.Equal(field, result.Error.Parameters["field"]);
    }

    [Fact]
    public void Course_NeedsSessionsAndDistinctIntakes()
    {
        var noSessions = DetailsJson.Read(BookableKind.Course, "{\"level\":\"all\",\"language\":\"ar\"}");
        var twice = DetailsJson.Read(BookableKind.Course,
            "{\"level\":\"all\",\"language\":\"ar\",\"sessions\":{\"count\":2,\"minutesEach\":60},\"intakes\":[{\"startsOn\":\"2027-01-10\",\"seats\":5},{\"startsOn\":\"2027-01-10\",\"seats\":5}]}");

        Assert.Equal("sessions.count", noSessions.Error.Parameters["field"]);
        Assert.Equal("intakes", twice.Error.Parameters["field"]);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[1,2]")]
    [InlineData("")]
    public void NotAnObject_IsMalformed(string json) =>
        Assert.Equal(BookablesErrorCodes.Details.Malformed, DetailsJson.Read(BookableKind.Activity, json).Error.Code);

    [Fact]
    public void Shape_IgnoresTexts_ButNotValues()
    {
        var details = Data.Details(BookableKind.Service);
        var translated = DetailsJson.Read(BookableKind.Service, Data.Translated(Data.Golden("service"))).Value;
        var cheaper = DetailsJson.Read(BookableKind.Service, Data.Golden("service").Replace("250", "200", StringComparison.Ordinal)).Value;

        Assert.Equal(DetailsJson.Shape(details), DetailsJson.Shape(translated));
        Assert.NotEqual(DetailsJson.Shape(details), DetailsJson.Shape(cheaper));
        Assert.NotEqual(DetailsJson.Write(details), DetailsJson.Write(translated));
    }

    [Fact]
    public void ErrorCatalog_MatchesTheCodes()
    {
        var catalog = ErrorCatalog.FromJson(Directory
            .GetFiles(AppContext.BaseDirectory, "*.errors.json", SearchOption.AllDirectories)
            .Select(path => new ErrorCatalogSource(Path.GetFileName(path), File.ReadAllText(path))));

        var inCode = typeof(BookablesErrorCodes).GetNestedTypes()
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(f => f.IsLiteral)
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToHashSet(StringComparer.Ordinal);
        var inCatalog = catalog.All.Where(d => d.Module == "Bookables").Select(d => d.Code).ToHashSet(StringComparer.Ordinal);

        Assert.NotEmpty(inCode);
        Assert.Empty(inCode.Except(inCatalog));
        Assert.Empty(inCatalog.Except(inCode));
    }
}
