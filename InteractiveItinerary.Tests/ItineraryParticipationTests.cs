using InteractiveItinerary.Entities;
using InteractiveItinerary.Events;
using InteractiveItinerary.Exceptions;
using InteractiveItinerary.Repositories;
using InteractiveItinerary.Services;

namespace InteractiveItinerary.Tests
{
    /// <summary>Test observer that records every notification it receives.</summary>
    public sealed class RecordingParticipationObserver : IItineraryParticipationObserver
    {
        private readonly List<ItineraryOpenedForParticipation> _received = new();

        public IReadOnlyList<ItineraryOpenedForParticipation> Received
        {
            get { lock (_received) return _received.ToList(); }
        }

        public Task OnItineraryOpenedForParticipationAsync(
            ItineraryOpenedForParticipation domainEvent,
            CancellationToken cancellationToken = default)
        {
            lock (_received) _received.Add(domainEvent);
            return Task.CompletedTask;
        }
    }

    /// <summary>US06 — domain guards, Observer Pattern and service-layer participation management.</summary>
    public class ItineraryParticipationTests
    {
        private static readonly DateTime PublishedAt = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);

        private static Itinerary MakePublished(int id = 7, int editorId = 3) => new()
        {
            Id = id,
            EditorId = editorId,
            Title = "Published",
            Status = ItineraryStatus.PUBLISHED,
            PublishedAt = PublishedAt
        };

        private static Itinerary MakeDraft() => new() { Id = 8, Title = "Draft", Status = ItineraryStatus.DRAFT };

        // ---------- Domain guards ----------

        [Fact]
        public void NewItinerary_DefaultsToClosedParticipation()
        {
            var itinerary = new Itinerary();

            Assert.Equal(ParticipationStatus.CLOSED, itinerary.ParticipationStatus);
            Assert.False(itinerary.IsOpenForParticipation);
            Assert.False(itinerary.CanAcceptProposals);
        }

        [Fact]
        public void OpenParticipation_OnPublished_OpensWithoutChangingLifecycleAndReturnsEvent()
        {
            var itinerary = MakePublished();

            var domainEvent = itinerary.OpenParticipation();

            Assert.Equal(ParticipationStatus.OPEN, itinerary.ParticipationStatus);
            Assert.True(itinerary.IsOpenForParticipation);
            Assert.True(itinerary.CanAcceptProposals);
            Assert.Equal(ItineraryStatus.PUBLISHED, itinerary.Status);
            Assert.Equal(PublishedAt, itinerary.PublishedAt);

            Assert.Equal(7, domainEvent.ItineraryId);
            Assert.Equal(3, domainEvent.EditorId);
            Assert.Equal(DateTimeKind.Utc, domainEvent.OccurredAtUtc.Kind);
        }

        [Fact]
        public void CloseParticipation_OnOpenPublished_ClosesWithoutChangingLifecycle()
        {
            var itinerary = MakePublished();
            itinerary.OpenParticipation();

            itinerary.CloseParticipation();

            Assert.Equal(ParticipationStatus.CLOSED, itinerary.ParticipationStatus);
            Assert.False(itinerary.IsOpenForParticipation);
            Assert.False(itinerary.CanAcceptProposals);
            Assert.Equal(ItineraryStatus.PUBLISHED, itinerary.Status);
            Assert.Equal(PublishedAt, itinerary.PublishedAt);
        }

        [Fact]
        public void EnsureOpenForParticipation_SucceedsOnlyWhenPublishedAndOpen()
        {
            var open = MakePublished();
            open.OpenParticipation();
            open.EnsureOpenForParticipation();

            Assert.Throws<ItineraryStateConflictException>(() => MakePublished().EnsureOpenForParticipation());
            Assert.Throws<ItineraryStateConflictException>(() => MakeDraft().EnsureOpenForParticipation());
        }

        [Fact]
        public void ParticipationTransitions_OnDraft_ThrowConflictAndLeaveStateUnchanged()
        {
            var draft = MakeDraft();

            Assert.Throws<ItineraryStateConflictException>(() => draft.OpenParticipation());
            Assert.Throws<ItineraryStateConflictException>(() => draft.CloseParticipation());

            Assert.Equal(ItineraryStatus.DRAFT, draft.Status);
            Assert.Equal(ParticipationStatus.CLOSED, draft.ParticipationStatus);
            Assert.Null(draft.PublishedAt);
        }

        [Fact]
        public void RedundantParticipationTransitions_ThrowConflict()
        {
            var itinerary = MakePublished();

            Assert.Throws<ItineraryStateConflictException>(() => itinerary.CloseParticipation()); // CLOSED -> CLOSED

            itinerary.OpenParticipation();
            Assert.Throws<ItineraryStateConflictException>(() => itinerary.OpenParticipation()); // OPEN -> OPEN
            Assert.Equal(ParticipationStatus.OPEN, itinerary.ParticipationStatus);
        }

        // ---------- Observer Pattern (publisher) ----------

        [Fact]
        public async Task Publisher_NotifiesAllSubscribedObservers_AndUnsubscribeStopsNotifications()
        {
            var injected = new RecordingParticipationObserver();
            var runtime = new RecordingParticipationObserver();
            var publisher = new ItineraryEventPublisher(new[] { injected });
            publisher.Subscribe(runtime);
            publisher.Subscribe(runtime); // duplicate subscriptions are ignored

            var first = new ItineraryOpenedForParticipation(1, 2, DateTime.UtcNow);
            await publisher.NotifyItineraryOpenedAsync(first);

            Assert.Equal(new[] { first }, injected.Received);
            Assert.Equal(new[] { first }, runtime.Received);

            publisher.Unsubscribe(runtime);
            var second = new ItineraryOpenedForParticipation(3, 4, DateTime.UtcNow);
            await publisher.NotifyItineraryOpenedAsync(second);

            Assert.Equal(new[] { first, second }, injected.Received);
            Assert.Equal(new[] { first }, runtime.Received);
        }

        [Fact]
        public async Task Publisher_FailingObserver_DoesNotPreventOtherObserversFromBeingNotified()
        {
            var healthy = new RecordingParticipationObserver();
            var publisher = new ItineraryEventPublisher(new IItineraryParticipationObserver[] { new ThrowingObserver(), healthy });

            await publisher.NotifyItineraryOpenedAsync(new ItineraryOpenedForParticipation(1, 1, DateTime.UtcNow));

            Assert.Single(healthy.Received);
        }

        private sealed class ThrowingObserver : IItineraryParticipationObserver
        {
            public Task OnItineraryOpenedForParticipationAsync(ItineraryOpenedForParticipation domainEvent, CancellationToken cancellationToken = default)
                => throw new InvalidOperationException("observer failure");
        }

        // ---------- Service layer ----------

        private static async Task<int> SeedAsync(TestSqliteDb db, ItineraryStatus status, int editorId = 1)
        {
            using var ctx = db.CreateContext();
            var saved = await new ItineraryRepository(ctx).AddAsync(new Itinerary
            {
                Title = "Seeded",
                Description = "Seeded description",
                Theme = "Culture",
                GeographicArea = "Italy",
                EditorId = editorId,
                Status = status
            });
            return saved.Id;
        }

        private static (ItineraryService Service, RecordingParticipationObserver Observer) CreateService(
            Data.ItineraryDbContext ctx)
        {
            var observer = new RecordingParticipationObserver();
            var service = new ItineraryService(new ItineraryRepository(ctx), eventPublisher: new ItineraryEventPublisher(new[] { observer }));
            return (service, observer);
        }

        [Fact]
        public async Task SetParticipationAsync_OpenThenClose_PersistsKeepsPublishedAndNotifiesOnlyOnOpen()
        {
            using var db = new TestSqliteDb();
            var id = await SeedAsync(db, ItineraryStatus.PUBLISHED, editorId: 5);

            DateTime? originalPublishedAt;
            using (var ctx = db.CreateContext())
                originalPublishedAt = (await new ItineraryRepository(ctx).GetByIdAsync(id))!.PublishedAt;

            using (var ctx = db.CreateContext())
            {
                var (svc, observer) = CreateService(ctx);

                var opened = await svc.SetParticipationAsync(id, isOpen: true, editorId: 5);
                Assert.Equal(ParticipationStatus.OPEN, opened.ParticipationStatus);
                Assert.True(opened.IsOpenForParticipation);
                Assert.Equal(ItineraryStatus.PUBLISHED, opened.Status);

                var evt = Assert.Single(observer.Received);
                Assert.Equal(id, evt.ItineraryId);
                Assert.Equal(5, evt.EditorId);

                var closed = await svc.SetParticipationAsync(id, isOpen: false, editorId: 5);
                Assert.Equal(ParticipationStatus.CLOSED, closed.ParticipationStatus);
                Assert.False(closed.IsOpenForParticipation);
                Assert.Single(observer.Received); // closing emits nothing
            }

            using (var ctx = db.CreateContext())
            {
                var repo = new ItineraryRepository(ctx);
                var reloaded = (await repo.GetByIdAsync(id))!;
                Assert.Equal(ParticipationStatus.CLOSED, reloaded.ParticipationStatus);
                Assert.Equal(ItineraryStatus.PUBLISHED, reloaded.Status);
                Assert.Equal(originalPublishedAt, reloaded.PublishedAt);

                // AC06: editor, date and time are persisted for every participation status change.
                var history = await repo.GetParticipationHistoryAsync(id);
                Assert.Equal(2, history.Count);

                Assert.Equal(5, history[0].EditorId);
                Assert.Equal(ParticipationStatus.CLOSED, history[0].PreviousStatus);
                Assert.Equal(ParticipationStatus.OPEN, history[0].NewStatus);
                Assert.Equal(DateTimeKind.Utc, history[0].ChangedAtUtc.Kind);

                Assert.Equal(5, history[1].EditorId);
                Assert.Equal(ParticipationStatus.OPEN, history[1].PreviousStatus);
                Assert.Equal(ParticipationStatus.CLOSED, history[1].NewStatus);
                Assert.Equal(DateTimeKind.Utc, history[1].ChangedAtUtc.Kind);
                Assert.True(history[1].ChangedAtUtc >= history[0].ChangedAtUtc);
            }
        }

        [Fact]
        public async Task SetParticipationAsync_FailedTransitions_ThrowAndDoNotEmitEvent()
        {
            using var db = new TestSqliteDb();
            var draftId = await SeedAsync(db, ItineraryStatus.DRAFT, editorId: 1);
            var publishedId = await SeedAsync(db, ItineraryStatus.PUBLISHED, editorId: 1);

            using var ctx = db.CreateContext();
            var (svc, observer) = CreateService(ctx);

            await Assert.ThrowsAsync<ItineraryStateConflictException>(() => svc.SetParticipationAsync(draftId, true, 1));   // DRAFT -> 409
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.SetParticipationAsync(publishedId, true, 2));   // not owner -> 403
            await Assert.ThrowsAsync<KeyNotFoundException>(() => svc.SetParticipationAsync(99999, true, 1));                // missing -> 404
            await Assert.ThrowsAsync<ItineraryStateConflictException>(() => svc.SetParticipationAsync(publishedId, false, 1)); // CLOSED -> CLOSED

            Assert.Empty(observer.Received);

            await svc.SetParticipationAsync(publishedId, true, 1);
            await Assert.ThrowsAsync<ItineraryStateConflictException>(() => svc.SetParticipationAsync(publishedId, true, 1)); // OPEN -> OPEN
            Assert.Single(observer.Received);

            var repo = new ItineraryRepository(ctx);
            Assert.Empty(await repo.GetParticipationHistoryAsync(draftId));
            Assert.Single(await repo.GetParticipationHistoryAsync(publishedId));
        }

        [Fact]
        public async Task SetParticipationAsync_WithoutPublisher_StillUpdatesState()
        {
            using var db = new TestSqliteDb();
            var id = await SeedAsync(db, ItineraryStatus.PUBLISHED);

            using var ctx = db.CreateContext();
            var svc = new ItineraryService(new ItineraryRepository(ctx));

            var dto = await svc.SetParticipationAsync(id, true);
            Assert.Equal(ParticipationStatus.OPEN, dto.ParticipationStatus);
        }
    }
}
