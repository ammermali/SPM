using InteractiveItinerary.DTO;
using InteractiveItinerary.Entities;
using InteractiveItinerary.Exceptions;
using InteractiveItinerary.Repositories;
using InteractiveItinerary.Services;

namespace InteractiveItinerary.Tests
{
    public class PublishItineraryTests
    {
        private static StopRequestDTO MakeStopRequest(string name, double lat, double lon) => new()
        {
            Name = name,
            Description = $"{name} description",
            Latitude = lat,
            Longitude = lon,
            Address = $"{name} street"
        };

        [Fact]
        public async Task PublishAsync_FullLifecycle_PublishesPreservesOrderAndBlocksSubsequentEdits()
        {
            using var db = new TestSqliteDb();
            int itineraryId, s1Id, s2Id;

            using (var ctx = db.CreateContext())
            {
                var svc = new ItineraryService(new ItineraryRepository(ctx));
                var draft = await svc.CreateDraftAsync(new CreateItineraryDTO
                {
                    Title = "Classic Rome",
                    Theme = "History",
                    Description = "Ancient landmarks",
                    GeographicArea = "Rome"
                });
                itineraryId = draft.Id;

                s1Id = (await svc.AddStopAsync(itineraryId, MakeStopRequest("Colosseum", 41.8902, 12.4922))).Id;
                s2Id = (await svc.AddStopAsync(itineraryId, MakeStopRequest("Pantheon", 41.8986, 12.4769))).Id;

                // Reverse order before publishing
                await svc.ReorderStopsAsync(itineraryId, new[] { s2Id, s1Id });

                var published = await svc.PublishAsync(itineraryId);
                Assert.Equal(ItineraryStatus.PUBLISHED, published.Status);
                Assert.NotNull(published.PublishedAt);
                Assert.Equal(DateTimeKind.Utc, published.PublishedAt.Value.Kind);
                Assert.Equal(new[] { s2Id, s1Id }, published.Stops);
            }

            // Subsequent edit/publish attempts in a fresh context are all blocked with ItineraryStateConflictException.
            using (var ctx = db.CreateContext())
            {
                var svc = new ItineraryService(new ItineraryRepository(ctx));

                await Assert.ThrowsAsync<ItineraryStateConflictException>(() =>
                    svc.AddStopAsync(itineraryId, MakeStopRequest("Trevi", 41.9009, 12.4833)));
                await Assert.ThrowsAsync<ItineraryStateConflictException>(() =>
                    svc.UpdateStopAsync(itineraryId, s1Id, MakeStopRequest("Edited", 41.89, 12.49)));
                await Assert.ThrowsAsync<ItineraryStateConflictException>(() =>
                    svc.RemoveStopAsync(itineraryId, s1Id));
                await Assert.ThrowsAsync<ItineraryStateConflictException>(() =>
                    svc.ReorderStopsAsync(itineraryId, new[] { s1Id, s2Id }));
                await Assert.ThrowsAsync<ItineraryStateConflictException>(() =>
                    svc.PublishAsync(itineraryId));

                // Public read still returns the published itinerary with its preserved stop order.
                var reopened = await svc.GetByIdAsync(itineraryId);
                Assert.NotNull(reopened);
                Assert.Equal(ItineraryStatus.PUBLISHED, reopened.Status);
                Assert.Equal(new[] { s2Id, s1Id }, reopened.Stops);
            }
        }

        [Fact]
        public async Task PublishAsync_EmptyOrIncompleteDraft_ThrowsPublishValidationExceptionWithAllErrorsAndStaysDraft()
        {
            using var db = new TestSqliteDb();
            int emptyId, oneStopId, missingDescId;

            using (var ctx = db.CreateContext())
            {
                var repo = new ItineraryRepository(ctx);
                var svc = new ItineraryService(repo);

                emptyId = (await svc.CreateDraftAsync(new CreateItineraryDTO
                {
                    Title = "Empty",
                    Theme = "Art",
                    Description = "Desc",
                    GeographicArea = "Italy"
                })).Id;

                oneStopId = (await svc.CreateDraftAsync(new CreateItineraryDTO
                {
                    Title = "One Stop",
                    Theme = "Art",
                    Description = "Desc",
                    GeographicArea = "Italy"
                })).Id;
                await svc.AddStopAsync(oneStopId, MakeStopRequest("Only Stop", 41.91, 12.51));

                missingDescId = (await repo.AddAsync(new Itinerary
                {
                    Title = "No Desc",
                    Theme = "Art",
                    Description = "   ",
                    Stops = { TestSqliteDb.MakeStop("S1", 41.91, 12.51), TestSqliteDb.MakeStop("S2", 41.92, 12.52) }
                })).Id;
            }

            using (var ctx = db.CreateContext())
            {
                var svc = new ItineraryService(new ItineraryRepository(ctx));

                await Assert.ThrowsAsync<PublishValidationException>(() => svc.PublishAsync(emptyId));
                await Assert.ThrowsAsync<PublishValidationException>(() => svc.PublishAsync(oneStopId));
                var descEx = await Assert.ThrowsAsync<PublishValidationException>(() => svc.PublishAsync(missingDescId));
                Assert.Contains(descEx.Errors, e => e.Contains("description", StringComparison.OrdinalIgnoreCase));

                foreach (var id in new[] { emptyId, oneStopId, missingDescId })
                {
                    var draft = await svc.GetByIdAsync(id);
                    Assert.NotNull(draft);
                    Assert.Equal(ItineraryStatus.DRAFT, draft.Status);
                    Assert.Null(draft.PublishedAt);
                }
            }
        }
    }
}
