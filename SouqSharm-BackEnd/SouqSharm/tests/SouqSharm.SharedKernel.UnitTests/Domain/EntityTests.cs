using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.SharedKernel.UnitTests;

public sealed class EntityTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 27, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Entities_WithSameIdAndType_AreEqual()
    {
        var id = Guid.NewGuid();

        var first = new TestOrder(id);
        var second = new TestOrder(id);

        Assert.Equal(first, second);
        Assert.True(first == second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void Entities_WithDifferentIds_AreNotEqual()
    {
        Assert.NotEqual(new TestOrder(Guid.NewGuid()), new TestOrder(Guid.NewGuid()));
    }

    [Fact]
    public void Entities_OfDifferentTypes_WithSameId_AreNotEqual()
    {
        var id = Guid.NewGuid();

        Entity<Guid> order = new TestOrder(id);
        Entity<Guid> booking = new TestBooking(id);

        Assert.False(order.Equals(booking));
    }

    [Fact]
    public void AggregateRoot_RaisesAndClearsDomainEvents()
    {
        var order = new TestOrder(Guid.NewGuid());

        order.Place(Now);

        var domainEvent = Assert.Single(order.DomainEvents);
        var placed = Assert.IsType<TestOrderPlaced>(domainEvent);
        Assert.Equal(order.Id, placed.OrderId);
        Assert.Equal(Now, placed.OccurredOnUtc);
        Assert.NotEqual(Guid.Empty, placed.EventId);

        order.ClearDomainEvents();

        Assert.Empty(order.DomainEvents);
    }

    private sealed class TestOrder(Guid id) : AggregateRoot<Guid>(id)
    {
        public void Place(DateTimeOffset at) => Raise(new TestOrderPlaced(Id, at));
    }

    private sealed class TestBooking(Guid id) : AggregateRoot<Guid>(id);

    private sealed record TestOrderPlaced(Guid OrderId, DateTimeOffset At) : DomainEvent(At);
}
