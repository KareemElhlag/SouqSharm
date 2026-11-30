namespace SouqSharm.SharedServices.NotificationCenter.Domain.Outbox;

/// <summary>Pending → Sent | Dead (gave up after the last attempt) | Expired (too late to be useful). Final states never change.</summary>
public enum OutboxStatus
{
    Pending = 0,
    Sent = 1,
    Dead = 2,
    Expired = 3,
}
