using InteractiveItinerary.DTO;
using InteractiveItinerary.Entities;
using InteractiveItinerary.Repositories;
using InteractiveItinerary.Services;
using Microsoft.EntityFrameworkCore;

namespace InteractiveItinerary.Tests
{
    public class ReorderSequenceTests
    {
        [Fact]
        public async Task AddStopAsync_SharedStopAcrossItineraries_AppendsWithoutModifyingOtherItinerary()
        {
            using var db = new TestSqliteDb();
            int firstItineraryId, secondItineraryId, sharedStopId, secondStopId;

            using (var ctx = db.CreateContext())
            {
                var shared = TestSqliteDb.MakeStop("Piazza Navona", 41.8992, 12.4731);
                var s2 = TestSqliteDb.MakeStop("Campo de' Fiori", 41.8956, 12.4722);
                ctx.Stops.AddRange(shared, s2);
                await ctx.SaveChangesAsync();
                sharedStopId = shared.Id;
                secondStopId = s2.Id;

                var svc = new ItineraryService(new ItineraryRepository(ctx));
                firstItineraryId = (await svc.CreateDraftAsync(new CreateItineraryDTO { Title = "Route A" })).Id;
                secondItineraryId = (await svc.CreateDraftAsync(new CreateItineraryDTO { Title = "Route B" })).Id;

                await svc.AddStopAsync(firstItineraryId, sharedStopId);
                await svc.AddStopAsync(secondItineraryId, secondStopId);
            }

            using (var ctx = db.CreateContext())
            {
                var svc = new ItineraryService(new ItineraryRepository(ctx));
                var updatedSecond = await svc.AddStopAsync(secondItineraryId, sharedStopId);

                Assert.Equal(new[] { secondStopId, sharedStopId }, updatedSecond.Stops);
            }

            using (var ctx = db.CreateContext())
            {
                var repo = new ItineraryRepository(ctx);
                var firstReloaded = await repo.GetByIdAsync(firstItineraryId);
                var secondReloaded = await repo.GetByIdAsync(secondItineraryId);

                Assert.NotNull(firstReloaded);
                Assert.NotNull(secondReloaded);
                Assert.Equal(new[] { sharedStopId }, firstReloaded.Stops.Select(s => s.Id));
                Assert.Equal(new[] { secondStopId, sharedStopId }, secondReloaded.Stops.Select(s => s.Id));
                Assert.Equal(2, await ctx.Stops.CountAsync());
            }
        }

        [Fact]
        public async Task RemoveStopAsync_CompactsRemainingSequencePositions()
        {
            using var db = new TestSqliteDb();
            int itineraryId, s1Id, s2Id, s3Id;

            using (var ctx = db.CreateContext())
            {
                var s1 = TestSqliteDb.MakeStop("Stop 1", 41.91, 12.51);
                var s2 = TestSqliteDb.MakeStop("Stop 2", 41.92, 12.52);
                var s3 = TestSqliteDb.MakeStop("Stop 3", 41.93, 12.53);
                ctx.Stops.AddRange(s1, s2, s3);
                await ctx.SaveChangesAsync();
                (s1Id, s2Id, s3Id) = (s1.Id, s2.Id, s3.Id);

                var svc = new ItineraryService(new ItineraryRepository(ctx));
                itineraryId = (await svc.CreateDraftAsync(new CreateItineraryDTO { Title = "Compact Test" })).Id;
                await svc.AddStopAsync(itineraryId, s1Id);
                await svc.AddStopAsync(itineraryId, s2Id);
                await svc.AddStopAsync(itineraryId, s3Id);
            }

            using (var ctx = db.CreateContext())
            {
                var svc = new ItineraryService(new ItineraryRepository(ctx));
                await svc.RemoveStopAsync(itineraryId, s2Id);
            }

            using (var ctx = db.CreateContext())
            {
                var joins = await ctx.ItineraryStops
                    .Where(j => j.ItineraryId == itineraryId)
                    .OrderBy(j => j.Position)
                    .ToListAsync();

                Assert.Equal(new[] { s1Id, s3Id }, joins.Select(j => j.StopId));
                Assert.Equal(new[] { 0, 1 }, joins.Select(j => j.Position));
                Assert.Equal(3, await ctx.Stops.CountAsync());
            }
        }

        [Fact]
        public async Task ReorderStopsAsync_DuplicateUnlinkedOrForeignStopIds_ThrowsException()
        {
            using var db = new TestSqliteDb();
            int itineraryId, s1Id, s2Id, unlinkedStopId;

            using (var ctx = db.CreateContext())
            {
                var s1 = TestSqliteDb.MakeStop("Linked 1", 41.91, 12.51);
                var s2 = TestSqliteDb.MakeStop("Linked 2", 41.92, 12.52);
                var unlinked = TestSqliteDb.MakeStop("Unlinked", 41.93, 12.53);
                ctx.Stops.AddRange(s1, s2, unlinked);
                await ctx.SaveChangesAsync();
                (s1Id, s2Id, unlinkedStopId) = (s1.Id, s2.Id, unlinked.Id);

                var svc = new ItineraryService(new ItineraryRepository(ctx));
                itineraryId = (await svc.CreateDraftAsync(new CreateItineraryDTO { Title = "Validation Test" })).Id;
                await svc.AddStopAsync(itineraryId, s1Id);
                await svc.AddStopAsync(itineraryId, s2Id);
            }

            using (var ctx = db.CreateContext())
            {
                var svc = new ItineraryService(new ItineraryRepository(ctx));

                // ID duplicato
                await Assert.ThrowsAnyAsync<Exception>(() =>
                    svc.ReorderStopsAsync(itineraryId, new[] { s1Id, s1Id }));

                // ID non associato a questo itinerario
                await Assert.ThrowsAnyAsync<Exception>(() =>
                    svc.ReorderStopsAsync(itineraryId, new[] { s1Id, unlinkedStopId }));

                // ID inesistente / estraneo
                await Assert.ThrowsAnyAsync<Exception>(() =>
                    svc.ReorderStopsAsync(itineraryId, new[] { s1Id, 99999 }));
            }
        }
    }
}
