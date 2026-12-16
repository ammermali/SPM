namespace InteractiveItinerary.Events
{
    /// <summary>
    /// Observer (Observer Pattern) notified about itinerary participation domain events.
    /// </summary>
    public interface IItineraryParticipationObserver
    {
        Task OnItineraryOpenedForParticipationAsync(
            ItineraryOpenedForParticipation domainEvent,
            CancellationToken cancellationToken = default);
    }
}
