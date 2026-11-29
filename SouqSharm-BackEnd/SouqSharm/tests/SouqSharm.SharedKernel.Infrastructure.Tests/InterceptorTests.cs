using Microsoft.EntityFrameworkCore;
using SouqSharm.SharedKernel.Infrastructure.Persistence;
using SouqSharm.SharedKernel.Paging;

namespace SouqSharm.SharedKernel.Infrastructure.Tests;

public sealed class InterceptorTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Insert_SetsCreatedAudit_AndUpdate_SetsModifiedAudit()
    {
        await using var host = new TestHost();
        var id = Guid.NewGuid();
        var createdAt = host.Clock.Now;

        await using (var scope = host.NewScope(out var db))
        {
            db.Products.Add(new Product(id, "Hotel"));
            await db.SaveChangesAsync(Ct);
        }

        host.Clock.Now = createdAt.AddHours(1);
        await using (var scope = host.NewScope(out var db))
        {
            var product = await db.Products.SingleAsync(p => p.Id == id, Ct);
            product.Rename("Hotel & Spa");
            await db.SaveChangesAsync(Ct);
        }

        await using (var scope = host.NewScope(out var db))
        {
            var product = await db.Products.SingleAsync(p => p.Id == id, Ct);
            Assert.Equal(createdAt, product.CreatedAtUtc);
            Assert.Equal(new TestCurrentUser().UserId, product.CreatedBy);
            Assert.Equal(createdAt.AddHours(1), product.ModifiedAtUtc);
            Assert.Equal(new TestCurrentUser().UserId, product.ModifiedBy);
        }
    }

    [Fact]
    public async Task Delete_IsSoft_AndQueryFilterHidesTheRow()
    {
        await using var host = new TestHost();
        var id = Guid.NewGuid();

        await using (var scope = host.NewScope(out var db))
        {
            db.Products.Add(new Product(id, "Tour"));
            await db.SaveChangesAsync(Ct);
        }

        await using (var scope = host.NewScope(out var db))
        {
            db.Products.Remove(await db.Products.SingleAsync(p => p.Id == id, Ct));
            await db.SaveChangesAsync(Ct);
        }

        await using (var scope = host.NewScope(out var db))
        {
            Assert.False(await db.Products.AnyAsync(p => p.Id == id, Ct));

            var deleted = await db.Products.IgnoreQueryFilters().SingleAsync(p => p.Id == id, Ct);
            Assert.True(deleted.IsDeleted);
            Assert.Equal(host.Clock.Now, deleted.DeletedAtUtc);
            Assert.Equal(host.Clock.Now, deleted.ModifiedAtUtc);
        }
    }

    [Fact]
    public async Task DomainEvents_AreDispatchedAfterSave_AndCleared()
    {
        await using var host = new TestHost();
        var product = new Product(Guid.NewGuid(), "Deal");
        product.Publish(host.Clock.Now);

        await using (var scope = host.NewScope(out var db))
        {
            db.Products.Add(product);
            await db.SaveChangesAsync(Ct);
        }

        var received = Assert.Single(host.Handler.Received);
        Assert.Equal(product.Id, received.ProductId);
        Assert.Empty(product.DomainEvents);
    }

    [Fact]
    public async Task SyncSaveChanges_WithPendingEvents_IsRejected()
    {
        await using var host = new TestHost();
        var product = new Product(Guid.NewGuid(), "Sync");
        product.Publish(host.Clock.Now);

        await using var scope = host.NewScope(out var db);
        db.Products.Add(product);

        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }

    [Fact]
    public async Task ToPagedListAsync_ReturnsPageAndTotal()
    {
        await using var host = new TestHost();

        await using (var scope = host.NewScope(out var db))
        {
            for (var i = 1; i <= 5; i++)
            {
                db.Products.Add(new Product(Guid.NewGuid(), $"P{i}"));
            }

            await db.SaveChangesAsync(Ct);
        }

        await using (var scope = host.NewScope(out var db))
        {
            var sort = new SortMap<Product>().Add("name", p => p.Name);
            var query = sort.Apply(db.Products, "-name").Value;

            var page = await query.ToPagedListAsync(new PageRequest(page: 2, pageSize: 2), Ct);

            Assert.Equal(5, page.TotalCount);
            Assert.Equal(3, page.TotalPages);
            Assert.Equal(new[] { "P3", "P2" }, page.Items.Select(p => p.Name));
        }
    }
}
