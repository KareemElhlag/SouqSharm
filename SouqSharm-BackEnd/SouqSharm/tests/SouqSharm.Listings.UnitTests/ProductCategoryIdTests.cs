using SouqSharm.Listings.Domain.Categories;

namespace SouqSharm.Listings.UnitTests;

/// <summary>Category ids are time-ordered from the time passed in (IClock), never from the machine clock.</summary>
public sealed class ProductCategoryIdTests
{
    [Fact]
    public void NewCategoryId_ComesFromTheGivenTime()
    {
        var now = new DateTimeOffset(2031, 5, 4, 3, 2, 1, TimeSpan.Zero);

        var category = ProductCategory.Create("clothes", Data.Ar("ملابس"), null, now).Value;

        var bytes = category.Id.Value.ToByteArray(bigEndian: true);
        long milliseconds = 0;
        for (var i = 0; i < 6; i++)
        {
            milliseconds = (milliseconds << 8) | bytes[i];
        }

        Assert.Equal(now.ToUnixTimeMilliseconds(), milliseconds);
    }
}
