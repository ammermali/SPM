namespace InteractiveItinerary.Entities
{
    /// <summary>
    /// Audit record capturing the editor, timestamp (UTC), and transition for every
    /// participation status change on an <see cref="Itinerary"/> (US06 AC06).
    /// </summary>
    public class ParticipationHistory
    {
        public int Id { get; set; }

        public int ItineraryId { get; set; }

        public int EditorId { get; set; }

        public ParticipationStatus PreviousStatus { get; set; }

        public ParticipationStatus NewStatus { get; set; }

        public DateTime ChangedAtUtc { get; set; }
    }
}
