using InteractiveItinerary.DTO;
using InteractiveItinerary.Entities;
using InteractiveItinerary.Repositories;
using InteractiveItinerary.Services;

namespace InteractiveItinerary.Tests
{
    public class ItineraryServiceTests
    {
        [Fact]
        public async Task CreateDraftAsync_MapsFieldsAndPersists_AC01()
        {
            using var db = new TestSqliteDb();
            using var ctx = db.CreateContext();
            var service = new ItineraryService(new ItineraryRepository(ctx));

            var input = new CreateItineraryDTO
            {
                Title = "Hidden Rome",
                Theme = "Architecture",
                Description = "Backstreet churches and courtyards.",
                GeographicArea = "Rome, Italy"
            };

            var created = await service.CreateDraftAsync(input);

            Assert.Equal("Hidden Rome", created.Title);
            Assert.Equal("Architecture", created.Theme);
            Assert.Equal("Backstreet churches and courtyards.", created.Description);
            Assert.Equal("Rome, Italy", created.GeographicArea);
            Assert.Empty(created.Stops);
        }

        [Fact]
        public async Task CreateDraftAsync_SetsDraftStatusAndExcludesFromPublishedCatalog_AC02()
        {
            using var db = new TestSqliteDb();

            int draftId;
            using (var ctx = db.CreateContext())
            {
                var service = new ItineraryService(new ItineraryRepository(ctx));
                var created = await service.CreateDraftAsync(new CreateItineraryDTO
                {
                    Title = "Street Food Tour",
                    Theme = "Food",
                    Description = "Local markets.",
                    GeographicArea = "Naples"
                });

                draftId = created.Id;
                Assert.Equal(ItineraryStatus.DRAFT, created.Status);
                Assert.Equal(ParticipationStatus.CLOSED, created.ParticipationStatus);
            }

            using (var ctx = db.CreateContext())
            {
                var repo = new ItineraryRepository(ctx);
                var published = await repo.GetByStatusAsync(ItineraryStatus.PUBLISHED);
                Assert.DoesNotContain(published, i => i.Id == draftId);
            }
        }

        [Fact]
        public async Task CreateDraftAsync_AssignsIncrementalIdsAndUtcTimestamps_AC03()
        {
            using var db = new TestSqliteDb();
            using var ctx = db.CreateContext();
            var service = new ItineraryService(new ItineraryRepository(ctx));

            var first = await service.CreateDraftAsync(new CreateItineraryDTO
            {
                Title = "First",
                Theme = "History",
                Description = "First desc",
                GeographicArea = "Florence"
            });
            var second = await service.CreateDraftAsync(new CreateItineraryDTO
            {
                Title = "Second",
                Theme = "Art",
                Description = "Second desc",
                GeographicArea = "Venice"
            });

            Assert.Equal(1, first.Id);
            Assert.Equal(2, second.Id);
            Assert.Equal(DateTimeKind.Utc, first.CreatedAt.Kind);
            Assert.Equal(first.CreatedAt, first.UpdatedAt);
        }

        [Fact]
        public async Task CreateDraftAsync_NullDto_ThrowsArgumentNullException_AC04()
        {
            using var db = new TestSqliteDb();
            using var ctx = db.CreateContext();
            var service = new ItineraryService(new ItineraryRepository(ctx));

            await Assert.ThrowsAsync<ArgumentNullException>(() => service.CreateDraftAsync(null!));
            Assert.Empty(ctx.Itineraries);
        }

        [Fact]
        public async Task CreateDraftAsync_ReopeningSavedDraftPreservesAllData_AC05()
        {
            using var db = new TestSqliteDb();

            int draftId;
            using (var ctx = db.CreateContext())
            {
                var service = new ItineraryService(new ItineraryRepository(ctx));
                var created = await service.CreateDraftAsync(new CreateItineraryDTO
                {
                    Title = "Baroque Walk",
                    Theme = "Baroque",
                    Description = "Evening walk",
                    GeographicArea = "Centro Storico"
                });
                draftId = created.Id;
            }

            using (var ctx = db.CreateContext())
            {
                var service = new ItineraryService(new ItineraryRepository(ctx));
                var reopened = await service.GetByIdAsync(draftId);

                Assert.NotNull(reopened);
                Assert.Equal("Baroque Walk", reopened.Title);
                Assert.Equal("Baroque", reopened.Theme);
                Assert.Equal("Evening walk", reopened.Description);
                Assert.Equal("Centro Storico", reopened.GeographicArea);
                Assert.Equal(ItineraryStatus.DRAFT, reopened.Status);
                Assert.Empty(reopened.Stops);
            }
        }

        [Fact]
        public async Task GetPublishedAsync_FiltersByThemeAndArea_ExcludesDrafts_AndPaginates()
        {
            using var db = new TestSqliteDb();

            using (var ctx = db.CreateContext())
            {
                var repo = new ItineraryRepository(ctx);
                await repo.AddAsync(new Itinerary
                {
                    Title = "Draft Architecture",
                    Theme = "Architecture",
                    GeographicArea = "Rome",
                    Status = ItineraryStatus.DRAFT
                });
                await repo.AddAsync(new Itinerary
                {
                    Title = "Rome Architecture 1",
                    Theme = "Architecture",
                    GeographicArea = "Rome",
                    Status = ItineraryStatus.PUBLISHED,
                    Stops = { TestSqliteDb.MakeStop("S1", 41.91, 12.51), TestSqliteDb.MakeStop("S2", 41.92, 12.52) }
                });
                await repo.AddAsync(new Itinerary
                {
                    Title = "Rome Architecture 2",
                    Theme = "Architecture",
                    GeographicArea = "Rome",
                    Status = ItineraryStatus.PUBLISHED
                });
                await repo.AddAsync(new Itinerary
                {
                    Title = "Rome Food",
                    Theme = "Food",
                    GeographicArea = "Rome",
                    Status = ItineraryStatus.PUBLISHED
                });
                await repo.AddAsync(new Itinerary
                {
                    Title = "Florence Architecture",
                    Theme = "Architecture",
                    GeographicArea = "Florence",
                    Status = ItineraryStatus.PUBLISHED
                });
            }

            using (var ctx = db.CreateContext())
            {
                var svc = new ItineraryService(new ItineraryRepository(ctx));

                var allPublished = await svc.GetPublishedAsync();
                Assert.Equal(4, allPublished.Count);
                Assert.DoesNotContain(allPublished, i => i.Status == ItineraryStatus.DRAFT);

                // Case-insensitive theme + area filter
                var romeArch = await svc.GetPublishedAsync(theme: "  architecture ", geographicArea: "ROME");
                Assert.Equal(new[] { "Rome Architecture 1", "Rome Architecture 2" }, romeArch.Select(i => i.Title));
                Assert.Equal(2, romeArch[0].Stops.Count);

                // Pagination
                var page1 = await svc.GetPublishedAsync(page: 1, pageSize: 2);
                var page2 = await svc.GetPublishedAsync(page: 2, pageSize: 2);
                Assert.Equal(2, page1.Count);
                Assert.Equal(2, page2.Count);
                Assert.Empty(page1.Select(i => i.Id).Intersect(page2.Select(i => i.Id)));

                await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => svc.GetPublishedAsync(page: 0));
                await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => svc.GetPublishedAsync(pageSize: 101));
            }
        }
    }
}
