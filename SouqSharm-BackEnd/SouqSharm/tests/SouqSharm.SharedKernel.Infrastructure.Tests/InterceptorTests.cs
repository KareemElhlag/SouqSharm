using Microsoft.EntityFrameworkCore;
using SouqSharm.SharedKernel.Infrastructure.Events;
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
    public async Task DomainEvents_AreStoredInTheOutboxOnSave_AndCleared_NotDispatchedFromMemory()
    {
        await using var host = new TestHost();
        var product = new Product(Guid.NewGuid(), "Deal");
        product.Publish(host.Clock.Now);

        await using (var scope = host.NewScope(out var db))
        {
            db.Products.Add(product);
            await db.SaveChangesAsync(Ct);
        }

        // Nothing is delivered from memory: the event is a stored Pending row for the dispatcher.
        Assert.Empty(host.Handler.Received);
        Assert.Empty(product.DomainEvents);
        await using (var scope = host.NewScope(out var db))
        {
            var row = await db.Set<DomainEventOutboxEntry>().SingleAsync(Ct);
            Assert.Equal(DomainEventOutboxStatus.Pending, row.Status);
            Assert.Contains(product.Id.ToString(), row.Payload, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task SyncSaveChanges_WithPendingEvents_StoresThemInTheOutbox()
    {
        await using var host = new TestHost();
        var product = new Product(Guid.NewGuid(), "Sync");
        product.Publish(host.Clock.Now);

        await using (var scope = host.NewScope(out var db))
        {
            db.Products.Add(product);
            db.SaveChanges();
        }

        Assert.Empty(host.Handler.Received);
        await using (var scope = host.NewScope(out var db))
        {
            Assert.Equal(1, await db.Set<DomainEventOutboxEntry>().CountAsync(Ct));
        }
    }

    [Fact]
    public async Task TwoDifferentEventsSharingAnEventId_FailTheSaveLoudly()
    {
        await using var host = new TestHost();
        var eventId = Guid.NewGuid();
        var first = new Product(Guid.NewGuid(), "First");
        first.PublishWithId(eventId, host.Clock.Now);
        var second = new Product(Guid.NewGuid(), "Second");
        second.PublishWithId(eventId, host.Clock.Now);

        await using var scope = host.NewScope(out var db);
        db.Products.AddRange(first, second);
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Ct));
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
