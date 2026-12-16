namespace InteractiveItinerary.Events
{
    /// <summary>
    /// Default observer: writes an audit log entry whenever an itinerary is opened for participation.
    /// </summary>
    public class LoggingItineraryParticipationObserver : IItineraryParticipationObserver
    {
        private readonly ILogger<LoggingItineraryParticipationObserver> _logger;

        public LoggingItineraryParticipationObserver(ILogger<LoggingItineraryParticipationObserver> logger)
        {
            _logger = logger;
        }

        public Task OnItineraryOpenedForParticipationAsync(
            ItineraryOpenedForParticipation domainEvent,
            CancellationToken cancellationToken = default)
        {
            _logger.LogInformation(
                "Itinerary {ItineraryId} was opened for participation by editor {EditorId} at {OccurredAtUtc:O}.",
                domainEvent.ItineraryId, domainEvent.EditorId, domainEvent.OccurredAtUtc);

            return Task.CompletedTask;
        }
    }
}
