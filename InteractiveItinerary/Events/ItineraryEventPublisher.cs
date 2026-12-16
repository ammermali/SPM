using Microsoft.Extensions.Logging.Abstractions;

namespace InteractiveItinerary.Events
{
    /// <summary>
    /// Dependency-free Observer Pattern subject. Observers registered in DI are subscribed automatically;
    /// further observers can be added or removed at runtime with <see cref="Subscribe"/> / <see cref="Unsubscribe"/>.
    /// </summary>
    public class ItineraryEventPublisher : IItineraryEventPublisher
    {
        private readonly List<IItineraryParticipationObserver> _observers = new();
        private readonly object _sync = new();
        private readonly ILogger<ItineraryEventPublisher> _logger;

        public ItineraryEventPublisher(
            IEnumerable<IItineraryParticipationObserver>? observers = null,
            ILogger<ItineraryEventPublisher>? logger = null)
        {
            _logger = logger ?? NullLogger<ItineraryEventPublisher>.Instance;

            foreach (var observer in observers ?? Enumerable.Empty<IItineraryParticipationObserver>())
                Subscribe(observer);
        }

        public void Subscribe(IItineraryParticipationObserver observer)
        {
            ArgumentNullException.ThrowIfNull(observer);

            lock (_sync)
            {
                if (!_observers.Contains(observer))
                    _observers.Add(observer);
            }
        }

        public void Unsubscribe(IItineraryParticipationObserver observer)
        {
            ArgumentNullException.ThrowIfNull(observer);

            lock (_sync)
            {
                _observers.Remove(observer);
            }
        }

        public async Task NotifyItineraryOpenedAsync(
            ItineraryOpenedForParticipation domainEvent,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(domainEvent);

            IItineraryParticipationObserver[] snapshot;
            lock (_sync)
            {
                snapshot = _observers.ToArray();
            }

            foreach (var observer in snapshot)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    await observer.OnItineraryOpenedForParticipationAsync(domainEvent, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // The state change is already persisted: a failing observer must not break the request
                    // or prevent the remaining observers from being notified.
                    _logger.LogError(ex,
                        "Observer {Observer} failed to handle ItineraryOpenedForParticipation for itinerary {ItineraryId}.",
                        observer.GetType().Name, domainEvent.ItineraryId);
                }
            }
        }
    }
}
