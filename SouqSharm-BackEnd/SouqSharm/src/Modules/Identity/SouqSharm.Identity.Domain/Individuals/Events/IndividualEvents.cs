using SouqSharm.Identity.Domain.Users;
using SouqSharm.SharedKernel.Domain;

namespace SouqSharm.Identity.Domain.Individuals.Events;

public sealed record IndividualRegistered(UserId IndividualId, DateTimeOffset At) : DomainEvent(At);

public sealed record JobSeekerProfileCreated(UserId IndividualId, DateTimeOffset At) : DomainEvent(At);
