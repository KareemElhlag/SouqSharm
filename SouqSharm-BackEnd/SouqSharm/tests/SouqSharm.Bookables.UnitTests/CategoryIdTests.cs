using SouqSharm.Bookables.Application.Categories;
using SouqSharm.SharedKernel.Primitives;

namespace SouqSharm.Bookables.UnitTests;

/// <summary>Category ids are time-ordered from the injected clock, never from the machine clock.</summary>
public sealed class CategoryIdTests
{
    [Fact]
    public async Task NewCategoryId_ComesFromTheInjectedClock()
    {
        var clock = new FakeClock { UtcNow = new DateTimeOffset(2031, 5, 4, 3, 2, 1, TimeSpan.Zero) };
        var categories = new FakeCategories();
        var handler = new CreateBookableCategoryHandler(categories, new FakeUnitOfWork(), SupportedLanguages.Default, clock);

        var created = await handler.HandleAsync(new CreateBookableCategoryCommand("courses", "padi", new Dictionary<string, string> { ["en"] = "PADI" }, null), CancellationToken.None);

        Assert.True(created.IsSuccess);
        Assert.Equal(clock.UtcNow.ToUnixTimeMilliseconds(), UnixMilliseconds(created.Value));
        Assert.Equal(created.Value, Assert.Single(categories.Items).Id.Value);
    }

    /// <summary>The first 48 bits of a version 7 GUID: Unix time in milliseconds.</summary>
    internal static long UnixMilliseconds(Guid id)
    {
        var bytes = id.ToByteArray(bigEndian: true);
        long milliseconds = 0;
        for (var i = 0; i < 6; i++)
        {
            milliseconds = (milliseconds << 8) | bytes[i];
        }

        return milliseconds;
    }
}
