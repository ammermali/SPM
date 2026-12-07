using InteractiveItinerary.Entities;
using InteractiveItinerary.Exceptions;

namespace InteractiveItinerary.Tests
{
    public class ItineraryAggregateTests
    {
        [Fact]
        public void AggregateMethods_WhenPublished_ThrowItineraryStateConflictException()
        {
            var stop = new Stop { Id = 1, Name = "S1", Description = "d", Location = new Location(41.9, 12.5, "a") };
            var itinerary = new Itinerary
            {
                Id = 10,
                Status = ItineraryStatus.PUBLISHED,
                Stops = { stop }
            };

            Assert.Throws<ItineraryStateConflictException>(() => itinerary.AddStop(new Stop { Id = 2 }));
            Assert.Throws<ItineraryStateConflictException>(() => itinerary.EditStop(1, "New", "d", stop.Location));
            Assert.Throws<ItineraryStateConflictException>(() => itinerary.RemoveStop(1));
            Assert.Throws<ItineraryStateConflictException>(() => itinerary.ReorderStops(new[] { 1 }));
        }

        [Fact]
        public void AggregateMethods_WhenDraft_EnforceInvariants()
        {
            var itinerary = new Itinerary { Id = 1, Status = ItineraryStatus.DRAFT };
            var stop1 = new Stop { Id = 1, Name = "One", Description = "d1", Location = new Location(1, 2, "a1") };
            var stop2 = new Stop { Id = 2, Name = "Two", Description = "d2", Location = new Location(3, 4, "a2") };

            itinerary.AddStop(stop1);
            itinerary.AddStop(stop2);
            Assert.Throws<InvalidOperationException>(() => itinerary.AddStop(new Stop { Id = 1 }));

            itinerary.EditStop(1, "One Edited", "d1b", new Location(5, 6, "a1b"));
            Assert.Equal("One Edited", stop1.Name);
            Assert.Throws<KeyNotFoundException>(() => itinerary.EditStop(99, "X", "d", stop1.Location));

            itinerary.ReorderStops(new[] { 2, 1 });
            Assert.Equal(new[] { 2, 1 }, itinerary.Stops.Select(s => s.Id));

            itinerary.RemoveStop(2);
            Assert.Equal(new[] { 1 }, itinerary.Stops.Select(s => s.Id));
            Assert.Throws<KeyNotFoundException>(() => itinerary.RemoveStop(2));
        }

        [Fact]
        public void AddAndEditStop_IdenticalCoordinatesInSameItinerary_ThrowsInvalidOperationException()
        {
            var itinerary = new Itinerary { Id = 1, Status = ItineraryStatus.DRAFT };
            var stop1 = new Stop { Id = 1, Name = "Stop 1", Description = "d1", Location = new Location(41.9, 12.5, "a1") };
            var stop2 = new Stop { Id = 2, Name = "Stop 2", Description = "d2", Location = new Location(42.0, 12.6, "a2") };

            itinerary.AddStop(stop1);
            itinerary.AddStop(stop2);

            // Adding a new stop at stop1's coordinates is rejected.
            Assert.Throws<InvalidOperationException>(() =>
                itinerary.AddStop(new Stop { Id = 0, Name = "Dup", Description = "d", Location = new Location(41.9, 12.5, "a3") }));

            // Editing stop2 to stop1's coordinates is rejected.
            Assert.Throws<InvalidOperationException>(() =>
                itinerary.EditStop(2, "Stop 2", "d2", new Location(41.9, 12.5, "a2")));

            // Editing stop1 while keeping its own coordinates is allowed.
            itinerary.EditStop(1, "Stop 1 Renamed", "d1", new Location(41.9, 12.5, "a1"));
            Assert.Equal("Stop 1 Renamed", stop1.Name);
        }

        [Fact]
        public void Publish_ValidDraft_TransitionsToPublishedSetsTimestampAndBecomesImmutable()
        {
            var s1 = new Stop { Id = 1, Name = "S1", Description = "d1", Location = new Location(41.9, 12.5, "a1") };
            var s2 = new Stop { Id = 2, Name = "S2", Description = "d2", Location = new Location(42.0, 12.6, "a2") };
            var itinerary = new Itinerary
            {
                Id = 1,
                Title = "Hidden Rome",
                Theme = "Architecture",
                Description = "Backstreet walk",
                Status = ItineraryStatus.DRAFT,
                Stops = { s1, s2 }
            };

            itinerary.Publish();

            Assert.Equal(ItineraryStatus.PUBLISHED, itinerary.Status);
            Assert.NotNull(itinerary.PublishedAt);
            Assert.Equal(DateTimeKind.Utc, itinerary.PublishedAt.Value.Kind);
            Assert.Equal(new[] { 1, 2 }, itinerary.Stops.Select(s => s.Id));

            // Once PUBLISHED, all mutations throw ItineraryStateConflictException.
            Assert.Throws<ItineraryStateConflictException>(() => itinerary.Publish());
            Assert.Throws<ItineraryStateConflictException>(() => itinerary.AddStop(new Stop { Id = 3 }));
            Assert.Throws<ItineraryStateConflictException>(() => itinerary.EditStop(1, "X", "d", s1.Location));
            Assert.Throws<ItineraryStateConflictException>(() => itinerary.RemoveStop(1));
            Assert.Throws<ItineraryStateConflictException>(() => itinerary.ReorderStops(new[] { 2, 1 }));
        }

        [Fact]
        public void Publish_MissingPreconditions_ReportsAllShortcomingsAndStaysDraft()
        {
            var s1 = new Stop { Id = 1, Name = "S1", Description = "d1", Location = new Location(41.9, 12.5, "a1") };

            var incomplete = new Itinerary
            {
                Title = "   ",
                Theme = null,
                Description = "",
                Stops = { s1 }
            };

            var ex = Assert.Throws<PublishValidationException>(() => incomplete.Publish());
            Assert.Equal(4, ex.Errors.Count);
            Assert.Contains(ex.Errors, e => e.Contains("title", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(ex.Errors, e => e.Contains("theme", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(ex.Errors, e => e.Contains("description", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(ex.Errors, e => e.Contains("2 stops", StringComparison.OrdinalIgnoreCase));
            Assert.Equal(ItineraryStatus.DRAFT, incomplete.Status);
        }
    }
}
