namespace InteractiveItinerary.Entities
{
    /// <summary>
    /// Represents a calculated route segment between two consecutive fixed stops in an itinerary.
    /// </summary>
    public class Segment
    {
        public int Id { get; set; }
        public int ItineraryId { get; set; }
        public int SequenceIndex { get; set; }
        public int FromStopId { get; set; }
        public int ToStopId { get; set; }
        public double DistanceMeters { get; set; }
        public double DurationSeconds { get; set; }
        public string Polyline { get; set; } = string.Empty;
        public bool IsEstimatedFallback { get; set; }
    }
}
