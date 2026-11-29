using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.Identity.Domain.Stores.Events;

public sealed record StoreRegistered(UserId StoreId, string StoreNumber, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreActivityAdded(UserId StoreId, string ActivityCode, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreSubmittedForVerification(UserId StoreId, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreApproved(UserId StoreId, Guid ApprovedBy, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreRejected(UserId StoreId, string Reason, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreSuspended(UserId StoreId, string Reason, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreReinstated(UserId StoreId, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreClosed(UserId StoreId, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreActivityActivated(UserId StoreId, string ActivityCode, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreActivityRejected(UserId StoreId, string ActivityCode, string Reason, DateTimeOffset At) : DomainEvent(At);
