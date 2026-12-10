using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.Stores.Domain.Stores;

public sealed record StoreCreated(StoreId StoreId, string StoreNumber, Guid CreatedBy, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreActivated(StoreId StoreId, Guid ActorId, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreSuspended(StoreId StoreId, string Reason, Guid ActorId, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreRestored(StoreId StoreId, Guid ActorId, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreClosed(StoreId StoreId, string Reason, Guid ActorId, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreOwnerLinked(StoreId StoreId, Guid UserId, Guid ActorId, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreOwnerUnlinked(StoreId StoreId, Guid UserId, Guid ActorId, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreCapabilitiesChanged(StoreId StoreId, StoreCapabilities Capabilities, Guid ActorId, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreCategoryChanged(StoreId StoreId, Guid CategoryId, Guid ActorId, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreCurrencyChanged(StoreId StoreId, string Currency, Guid ActorId, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreAddressVisibilityChanged(StoreId StoreId, bool Published, Guid ActorId, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreProfileEditSubmitted(StoreId StoreId, Guid RevisionId, Guid SubmittedBy, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreProfileEditApproved(StoreId StoreId, Guid RevisionId, Guid ReviewerId, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreProfileEditRejected(StoreId StoreId, Guid RevisionId, string Reason, Guid ReviewerId, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreMediaApproved(StoreId StoreId, Guid MediaId, Guid ReviewerId, DateTimeOffset At) : DomainEvent(At);

public sealed record StoreMediaRejected(StoreId StoreId, Guid MediaId, string Reason, Guid ReviewerId, DateTimeOffset At) : DomainEvent(At);
