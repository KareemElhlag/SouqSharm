using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedKernel.Results;
using SouqSharm.SharedServices.Contracts.Providers;

namespace SouqSharm.SharedServices.Contracts.Maps;

public interface IMapsProvider : IProvider
{
    Task<Result<GeoPoint>> GeocodeAsync(string address, LanguageCode language, CancellationToken cancellationToken = default);

    Task<Result<RouteInfo>> GetRouteAsync(GeoPoint from, GeoPoint to, CancellationToken cancellationToken = default);
}

public sealed record GeoPoint(double Latitude, double Longitude);

public sealed record RouteInfo(int DistanceInMeters, TimeSpan Duration);
