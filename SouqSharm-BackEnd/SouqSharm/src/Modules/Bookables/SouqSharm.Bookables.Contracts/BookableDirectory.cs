namespace SouqSharm.Bookables.Contracts;

/// <summary>What another module may know about an activity, a course or a service.</summary>
/// <param name="Kind">"activity", "course" or "service".</param>
/// <param name="IsVisible">Approved and not archived (the store state is checked by the caller).</param>
public sealed record BookableInfo(Guid BookableId, Guid StoreId, string Kind, bool IsVisible);

public interface IBookableDirectory
{
    Task<BookableInfo?> GetAsync(Guid bookableId, CancellationToken cancellationToken = default);
}
