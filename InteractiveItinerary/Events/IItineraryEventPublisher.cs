namespace InteractiveItinerary.Events
{
    /// <summary>
    /// Subject (Observer Pattern) that keeps a list of participation observers and notifies them of domain events.
    /// </summary>
    public interface IItineraryEventPublisher
    {
        void Subscribe(IItineraryParticipationObserver observer);

        void Unsubscribe(IItineraryParticipationObserver observer);

        Task NotifyItineraryOpenedAsync(
            ItineraryOpenedForParticipation domainEvent,
            CancellationToken cancellationToken = default);
    }
}
