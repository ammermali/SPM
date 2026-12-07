using InteractiveItinerary.Entities;

namespace InteractiveItinerary.DTO
{
    public class SegmentDTO
    {
        public int Id { get; set; }
        public int SequenceIndex { get; set; }
        public int FromStopId { get; set; }
        public int ToStopId { get; set; }
        public double DistanceMeters { get; set; }
        public double DurationSeconds { get; set; }
        public string Polyline { get; set; } = string.Empty;
        public bool IsEstimatedFallback { get; set; }

        public SegmentDTO()
        {
        }

        public SegmentDTO(Segment segment)
        {
            Id = segment.Id;
            SequenceIndex = segment.SequenceIndex;
            FromStopId = segment.FromStopId;
            ToStopId = segment.ToStopId;
            DistanceMeters = segment.DistanceMeters;
            DurationSeconds = segment.DurationSeconds;
            Polyline = segment.Polyline;
            IsEstimatedFallback = segment.IsEstimatedFallback;
        }
    }
}
