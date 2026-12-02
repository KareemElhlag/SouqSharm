using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.Identity.Domain.Users.Events;

public sealed record UserLockedOut(UserId UserId, DateTimeOffset LockedUntilUtc, DateTimeOffset At) : DomainEvent(At);

public sealed record PasswordChanged(UserId UserId, DateTimeOffset At) : DomainEvent(At);

public sealed record UserSuspended(UserId UserId, string Reason, Guid ActorId, DateTimeOffset At) : DomainEvent(At);

public sealed record UserReactivated(UserId UserId, Guid ActorId, DateTimeOffset At) : DomainEvent(At);

public sealed record UserClosed(UserId UserId, DateTimeOffset At) : DomainEvent(At);
