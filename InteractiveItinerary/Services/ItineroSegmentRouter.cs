using System.Globalization;
using InteractiveItinerary.Entities;
using Itinero;
using Itinero.Osm.Vehicles;
using Microsoft.Extensions.Logging.Abstractions;

namespace InteractiveItinerary.Services
{
    /// <summary>
    /// Routes walking segments using a shared read-only Itinero <see cref="RouterDb"/> when
    /// <c>Routing:RouterDbPath</c> is configured and exists on disk; otherwise delegates to the
    /// fallback <see cref="ISegmentRouter"/> (OSRM / Haversine).
    /// </summary>
    public sealed class ItineroSegmentRouter : ISegmentRouter
    {
        private readonly Router? _router;
        private readonly ISegmentRouter? _fallback;
        private readonly ILogger<ItineroSegmentRouter> _logger;

        public bool HasRouterDb => _router is not null;

        public ItineroSegmentRouter(
            string? routerDbPath = null,
            ISegmentRouter? fallback = null,
            ILogger<ItineroSegmentRouter>? logger = null)
        {
            _fallback = fallback;
            _logger = logger ?? NullLogger<ItineroSegmentRouter>.Instance;

            if (!string.IsNullOrWhiteSpace(routerDbPath) && File.Exists(routerDbPath))
            {
                try
                {
                    using var stream = File.OpenRead(routerDbPath);
                    var routerDb = RouterDb.Deserialize(stream);
                    _router = new Router(routerDb);
                    _logger.LogInformation("Loaded Itinero RouterDb from {Path}.", routerDbPath);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to load Itinero RouterDb at {Path}; falling back to {Fallback}.",
                        routerDbPath, _fallback?.GetType().Name ?? "Haversine");
                }
            }
        }

        public async Task<SegmentRouteResult> CalculateSegmentAsync(
            Location from,
            Location to,
            CancellationToken cancellationToken = default)
        {
            if (_router is not null)
            {
                try
                {
                    var profile = Vehicle.Pedestrian.Fastest();
                    var start = _router.Resolve(profile, (float)from.Latitude, (float)from.Longitude);
                    var end = _router.Resolve(profile, (float)to.Latitude, (float)to.Longitude);
                    var route = _router.Calculate(profile, start, end);

                    var line = string.Format(
                        CultureInfo.InvariantCulture,
                        "{0},{1};{2},{3}",
                        from.Latitude, from.Longitude, to.Latitude, to.Longitude);

                    return new SegmentRouteResult(
                        Math.Round(route.TotalDistance, 1),
                        Math.Round(route.TotalTime, 1),
                        line,
                        IsEstimatedFallback: false);
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Itinero routing failed between ({Lat1},{Lon1}) and ({Lat2},{Lon2}); using fallback.",
                        from.Latitude, from.Longitude, to.Latitude, to.Longitude);
                }
            }

            if (_fallback is not null)
                return await _fallback.CalculateSegmentAsync(from, to, cancellationToken);

            return OsrmSegmentRouter.EstimateFallback(from, to);
        }
    }
}
