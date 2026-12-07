using System.Globalization;
using System.Text.Json;
using InteractiveItinerary.Entities;

namespace InteractiveItinerary.Services
{
    /// <summary>
    /// Calculates walking route segments via the OpenStreetMap-based OSRM API,
    /// falling back to Haversine straight-line estimation when OSRM is unreachable or cannot route.
    /// </summary>
    public class OsrmSegmentRouter : ISegmentRouter
    {
        private const double WalkingSpeedMetersPerSecond = 1.4; // ~5 km/h
        private readonly HttpClient _httpClient;

        public OsrmSegmentRouter(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<SegmentRouteResult> CalculateSegmentAsync(
            Location from,
            Location to,
            CancellationToken cancellationToken = default)
        {
            try
            {
                var url = string.Format(
                    CultureInfo.InvariantCulture,
                    "route/v1/foot/{0},{1};{2},{3}?overview=full&geometries=polyline",
                    from.Longitude, from.Latitude, to.Longitude, to.Latitude);

                using var response = await _httpClient.GetAsync(url, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                    using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

                    if (doc.RootElement.TryGetProperty("code", out var code) &&
                        code.GetString() == "Ok" &&
                        doc.RootElement.TryGetProperty("routes", out var routes) &&
                        routes.GetArrayLength() > 0)
                    {
                        var route = routes[0];
                        var distance = route.GetProperty("distance").GetDouble();
                        var duration = route.GetProperty("duration").GetDouble();
                        var geometry = route.TryGetProperty("geometry", out var geom)
                            ? geom.GetString() ?? string.Empty
                            : string.Empty;

                        return new SegmentRouteResult(distance, duration, geometry, IsEstimatedFallback: false);
                    }
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                // Fall back to Haversine estimation when offline or OSRM times out.
            }

            return EstimateFallback(from, to);
        }

        public static SegmentRouteResult EstimateFallback(Location from, Location to)
        {
            var distanceMeters = HaversineMeters(from.Latitude, from.Longitude, to.Latitude, to.Longitude);
            var durationSeconds = Math.Round(distanceMeters / WalkingSpeedMetersPerSecond, 1);
            var line = string.Format(
                CultureInfo.InvariantCulture,
                "{0},{1};{2},{3}",
                from.Latitude, from.Longitude, to.Latitude, to.Longitude);

            return new SegmentRouteResult(Math.Round(distanceMeters, 1), durationSeconds, line, IsEstimatedFallback: true);
        }

        private static double HaversineMeters(double lat1, double lon1, double lat2, double lon2)
        {
            const double earthRadiusMeters = 6_371_000;
            var dLat = ToRadians(lat2 - lat1);
            var dLon = ToRadians(lon2 - lon1);

            var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                    Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2)) *
                    Math.Sin(dLon / 2) * Math.Sin(dLon / 2);

            var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
            return earthRadiusMeters * c;
        }

        private static double ToRadians(double degrees) => degrees * Math.PI / 180.0;
    }
}
