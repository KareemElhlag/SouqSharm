namespace SouqSharm.SharedServices.NotificationCenter.Domain.Outbox;

/// <summary>Channels that leave the system through a provider (in-app notifications never go through the outbox).</summary>
public enum DeliveryChannel
{
    Email = 1,
    Sms = 2,
}
