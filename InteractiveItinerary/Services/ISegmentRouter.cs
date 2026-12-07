using InteractiveItinerary.Entities;

namespace InteractiveItinerary.Services
{
    public sealed record SegmentRouteResult(
        double DistanceMeters,
        double DurationSeconds,
        string Polyline,
        bool IsEstimatedFallback);

    public interface ISegmentRouter
    {
        Task<SegmentRouteResult> CalculateSegmentAsync(
            Location from,
            Location to,
            CancellationToken cancellationToken = default);
    }
}
