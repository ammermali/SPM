using InteractiveItinerary.DTO;
using InteractiveItinerary.Entities;
using InteractiveItinerary.Exceptions;
using InteractiveItinerary.Repositories;
using InteractiveItinerary.Services;

namespace InteractiveItinerary.Tests
{
    /// <summary>US07 — domain guards, validation, detour-time eligibility, and ExperienceService unit tests.</summary>
    public class ExperienceDomainTests
    {
        private sealed class StubSegmentRouter : ISegmentRouter
        {
            private readonly Func<Location, Location, double> _durationSelector;

            public StubSegmentRouter(Func<Location, Location, double> durationSelector)
            {
                _durationSelector = durationSelector;
            }

            public Task<SegmentRouteResult> CalculateSegmentAsync(
                Location from,
                Location to,
                CancellationToken cancellationToken = default)
            {
                var duration = _durationSelector(from, to);
                return Task.FromResult(new SegmentRouteResult(duration * 1.4, duration, "stub", IsEstimatedFallback: false));
            }
        }

        private static async Task<(int ItineraryId, int StopAId, int StopBId, int StopCId)> SeedOpenPublishedItineraryAsync(
            TestSqliteDb db,
            double baselineABSeconds = 300)
        {
            using var ctx = db.CreateContext();
            var stopA = TestSqliteDb.MakeStop("Colosseum", 41.8902, 12.4922);
            var stopB = TestSqliteDb.MakeStop("Pantheon", 41.8986, 12.4769);
            var stopC = TestSqliteDb.MakeStop("Trevi", 41.9009, 12.4833);

            var itinerary = new Itinerary
            {
                Title = "Rome Walk",
                Description = "Classic landmarks",
                Theme = "History",
                GeographicArea = "Rome",
                EditorId = 1,
                Stops = { stopA, stopB, stopC }
            };
            itinerary.Publish();
            itinerary.OpenParticipation();

            var repo = new ItineraryRepository(ctx);
            var saved = await repo.AddAsync(itinerary);

            await repo.ReplaceSegmentsAsync(saved.Id, new[]
            {
                new Segment
                {
                    ItineraryId = saved.Id,
                    SequenceIndex = 0,
                    FromStopId = stopA.Id,
                    ToStopId = stopB.Id,
                    DistanceMeters = 1000,
                    DurationSeconds = baselineABSeconds,
                    Polyline = "seg-ab",
                    IsEstimatedFallback = false
                },
                new Segment
                {
                    ItineraryId = saved.Id,
                    SequenceIndex = 1,
                    FromStopId = stopB.Id,
                    ToStopId = stopC.Id,
                    DistanceMeters = 700,
                    DurationSeconds = 500,
                    Polyline = "seg-bc",
                    IsEstimatedFallback = false
                }
            });

            return (saved.Id, stopA.Id, stopB.Id, stopC.Id);
        }

        [Fact]
        public void CreateProposal_ForcesPendingStatus_AndEnforcesTouristApprovalGuard()
        {
            var exp = Experience.CreateProposal(
                itineraryId: 1,
                fromStopId: 10,
                toStopId: 11,
                operatorId: 42,
                title: "Gelato Tasting",
                description: "Artisanal tasting near Pantheon",
                latitude: 41.897,
                longitude: 12.477,
                address: "Via della Maddalena 12",
                priceIndication: 15.50m,
                detourDurationSeconds: 120);

            Assert.Equal(ExperienceStatus.PENDING, exp.Status);
            Assert.Equal(42, exp.OperatorId);
            Assert.Equal(15.50m, exp.PriceIndication);
            Assert.Equal(DateTimeKind.Utc, exp.CreatedAt.Kind);
            Assert.False(exp.IsSelectableByTourist);
            Assert.Throws<ItineraryStateConflictException>(() => exp.EnsureApprovedForTourist());

            exp.Reject();
            Assert.False(exp.IsSelectableByTourist);
            Assert.Throws<ItineraryStateConflictException>(() => exp.EnsureApprovedForTourist());

            exp.Approve();
            Assert.True(exp.IsSelectableByTourist);
            exp.EnsureApprovedForTourist();
        }

        [Fact]
        public async Task ProposeAsync_MissingAndInvalidFields_CollectsAllErrorsWithoutPersisting()
        {
            using var db = new TestSqliteDb();
            var (itineraryId, _, _, _) = await SeedOpenPublishedItineraryAsync(db);

            using var ctx = db.CreateContext();
            var expRepo = new ExperienceRepository(ctx);
            var svc = new ExperienceService(new ItineraryRepository(ctx), expRepo);

            var invalidDto = new ProposeExperienceDTO
            {
                FromStopId = 0,
                ToStopId = null,
                Title = "   ",
                Description = "",
                Latitude = 95.0,
                Longitude = null,
                Address = " ",
                PriceIndication = -5m
            };

            var ex = await Assert.ThrowsAsync<ExperienceValidationException>(() =>
                svc.ProposeAsync(itineraryId, invalidDto, operatorId: 7));

            Assert.Contains(ex.Errors, e => e.Contains("FromStopId", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(ex.Errors, e => e.Contains("ToStopId", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(ex.Errors, e => e.Contains("Title", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(ex.Errors, e => e.Contains("Description", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(ex.Errors, e => e.Contains("Latitude", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(ex.Errors, e => e.Contains("Longitude", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(ex.Errors, e => e.Contains("Address", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(ex.Errors, e => e.Contains("PriceIndication", StringComparison.OrdinalIgnoreCase));

            Assert.Empty(await expRepo.GetByItineraryIdAsync(itineraryId));
        }

        [Fact]
        public async Task ProposeAsync_DetourWithinThreshold_SucceedsAndStoresDeltaT()
        {
            using var db = new TestSqliteDb();
            var (itineraryId, stopAId, stopBId, _) = await SeedOpenPublishedItineraryAsync(db, baselineABSeconds: 300);

            // T(A->E) = 250s, T(E->B) = 200s, baseline T(A->B) = 300s => Δt = 150s <= 200s
            var router = new StubSegmentRouter((from, _) => from.Address.StartsWith("Colosseum") ? 250 : 200);

            using var ctx = db.CreateContext();
            var svc = new ExperienceService(
                new ItineraryRepository(ctx),
                new ExperienceRepository(ctx),
                router,
                maxDetourSeconds: 200);

            var result = await svc.ProposeAsync(itineraryId, new ProposeExperienceDTO
            {
                FromStopId = stopAId,
                ToStopId = stopBId,
                Title = "Espresso Stop",
                Description = "Historic roastery",
                Latitude = 41.894,
                Longitude = 12.485,
                Address = "Via Cavour 10",
                PriceIndication = 4.50m
            }, operatorId: 9);

            Assert.Equal("PENDING", result.Status);
            Assert.Equal(9, result.OperatorId);
            Assert.Equal(150.0, result.DetourDurationSeconds);
            Assert.Equal(4.50m, result.PriceIndication);
            Assert.Equal("Via Cavour 10", result.Location.Address);
        }

        [Fact]
        public async Task ProposeAsync_DetourExceedingThreshold_ThrowsExperienceValidationException()
        {
            using var db = new TestSqliteDb();
            var (itineraryId, stopAId, stopBId, _) = await SeedOpenPublishedItineraryAsync(db, baselineABSeconds: 300);

            // T(A->E) = 400s, T(E->B) = 400s, baseline T(A->B) = 300s => Δt = 500s > 200s
            var router = new StubSegmentRouter((_, _) => 400);

            using var ctx = db.CreateContext();
            var expRepo = new ExperienceRepository(ctx);
            var svc = new ExperienceService(
                new ItineraryRepository(ctx),
                expRepo,
                router,
                maxDetourSeconds: 200);

            var ex = await Assert.ThrowsAsync<ExperienceValidationException>(() =>
                svc.ProposeAsync(itineraryId, new ProposeExperienceDTO
                {
                    FromStopId = stopAId,
                    ToStopId = stopBId,
                    Title = "Far Winery",
                    Description = "Too far from route",
                    Latitude = 41.95,
                    Longitude = 12.60,
                    Address = "Via Appia 999",
                    PriceIndication = 25m
                }, operatorId: 9));

            Assert.Contains(ex.Errors, e => e.Contains("500", StringComparison.OrdinalIgnoreCase) && e.Contains("200", StringComparison.OrdinalIgnoreCase));
            Assert.Empty(await expRepo.GetByItineraryIdAsync(itineraryId));
        }

        [Fact]
        public async Task ItineroSegmentRouter_WithoutRouterDbFile_FallsBackCleanly()
        {
            var router = new ItineroSegmentRouter(routerDbPath: "nonexistent.routerdb");
            Assert.False(router.HasRouterDb);

            var result = await router.CalculateSegmentAsync(
                new Location(41.8902, 12.4922, "A"),
                new Location(41.8986, 12.4769, "B"));

            Assert.True(result.IsEstimatedFallback);
            Assert.True(result.DurationSeconds > 0);
        }
    }
}
