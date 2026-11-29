namespace SouqSharm.SharedServices.Contracts.Providers;

/// <summary>
/// Every replaceable external provider (e.g. "local" file storage, "s3", "twilio") implements this.
/// <see cref="Name"/> is the key used in configuration to pick the default provider.
/// </summary>
public interface IProvider
{
    string Name { get; }
}
