using SouqSharm.Identity.Contracts;

namespace SouqSharm.Bookables.UnitTests;

/// <summary>Answers for one subject: the ids in <see cref="Suspended"/> are blocked.</summary>
internal sealed class FakeHoldBlocker(HoldSubject subject) : IHoldBlocker
{
    public HashSet<Guid> Suspended { get; } = [];

    public HoldSubject Subject => subject;

    public Task<IReadOnlySet<Guid>> BlockedAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlySet<Guid>>(ids.Where(Suspended.Contains).ToHashSet());
}
