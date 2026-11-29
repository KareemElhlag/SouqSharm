namespace SouqSharm.SharedKernel.Domain;

/// <summary>
/// Marker for strongly typed ids, e.g.
/// <c>public readonly record struct BusinessId(Guid Value) : IStronglyTypedId&lt;Guid&gt;;</c>
/// Prevents passing a UserId where a BusinessId is expected.
/// </summary>
public interface IStronglyTypedId<out TValue>
    where TValue : notnull
{
    TValue Value { get; }
}
