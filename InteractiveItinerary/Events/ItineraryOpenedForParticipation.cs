namespace InteractiveItinerary.Events
{
    /// <summary>
    /// Domain event raised when a PUBLISHED itinerary transitions from CLOSED to OPEN participation.
    /// </summary>
    public sealed record ItineraryOpenedForParticipation(int ItineraryId, int EditorId, DateTime OccurredAtUtc);
}
