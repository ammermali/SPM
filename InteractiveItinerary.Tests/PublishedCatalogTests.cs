using System.Net;
using System.Net.Http.Json;
using InteractiveItinerary.DTO;
using InteractiveItinerary.Entities;
using InteractiveItinerary.Security;

namespace InteractiveItinerary.Tests
{
    public class PublishedCatalogTests : ApiIntegrationTestBase
    {
        private async Task<ItineraryDTO> CreateAndPublishAsync(
            string title,
            string theme,
            string area,
            double baseLat = 41.90)
        {
            var draft = (await (await Client.SendAsync(Request(HttpMethod.Post, "/api/itineraries/create", AppRoles.Editor,
                new CreateItineraryDTO
                {
                    Title = title,
                    Description = $"{title} description",
                    Theme = theme,
                    GeographicArea = area
                }))).Content.ReadFromJsonAsync<ItineraryDTO>())!;

            await Client.SendAsync(Request(HttpMethod.Post, $"/api/itineraries/{draft.Id}/stops", AppRoles.Editor,
                new StopRequestDTO { Name = "Stop A", Description = "dA", Latitude = baseLat, Longitude = 12.50, Address = "Addr A" }));
            await Client.SendAsync(Request(HttpMethod.Post, $"/api/itineraries/{draft.Id}/stops", AppRoles.Editor,
                new StopRequestDTO { Name = "Stop B", Description = "dB", Latitude = baseLat + 0.01, Longitude = 12.51, Address = "Addr B" }));

            var pub = await Client.SendAsync(Request(HttpMethod.Patch, $"/api/itineraries/{draft.Id}/publish", AppRoles.Editor));
            Assert.Equal(HttpStatusCode.OK, pub.StatusCode);
            return (await pub.Content.ReadFromJsonAsync<ItineraryDTO>())!;
        }

        [Fact]
        public async Task GetPublished_ExcludesDrafts_FiltersCaseInsensitively_AndPaginates_AC01_AC02_AC03()
        {
            await CreateAndPublishAsync("Rome Arch 1", "Architecture", "Rome", 41.89);
            await CreateAndPublishAsync("Rome Arch 2", "Architecture", "Rome", 41.91);
            await CreateAndPublishAsync("Florence Food", "Food", "Florence", 43.77);

            // Matching theme/area DRAFT that must never appear in published catalog
            await Client.SendAsync(Request(HttpMethod.Post, "/api/itineraries/create", AppRoles.Editor,
                new CreateItineraryDTO
                {
                    Title = "Unpublished Rome Arch",
                    Description = "Draft only",
                    Theme = "Architecture",
                    GeographicArea = "Rome"
                }));

            // AC01 + AC02: unauthenticated tourist sees only PUBLISHED
            var allResp = await Client.SendAsync(Request(HttpMethod.Get, "/api/itineraries/published"));
            Assert.Equal(HttpStatusCode.OK, allResp.StatusCode);
            var all = (await allResp.Content.ReadFromJsonAsync<List<ItineraryDTO>>())!;
            Assert.Equal(3, all.Count);
            Assert.All(all, i => Assert.Equal(ItineraryStatus.PUBLISHED, i.Status));
            Assert.DoesNotContain(all, i => i.Title == "Unpublished Rome Arch");

            // AC03: case-insensitive trimmed theme & area filtering
            var archOnly = (await (await Client.SendAsync(
                Request(HttpMethod.Get, "/api/itineraries/published?theme=%20architecture%20")))
                .Content.ReadFromJsonAsync<List<ItineraryDTO>>())!;
            Assert.Equal(new[] { "Rome Arch 1", "Rome Arch 2" }, archOnly.Select(i => i.Title));

            var romeFood = (await (await Client.SendAsync(
                Request(HttpMethod.Get, "/api/itineraries/published?theme=FOOD&geographicArea=florence")))
                .Content.ReadFromJsonAsync<List<ItineraryDTO>>())!;
            Assert.Single(romeFood);
            Assert.Equal("Florence Food", romeFood[0].Title);

            // Pagination across pages
            var page1 = (await (await Client.SendAsync(
                Request(HttpMethod.Get, "/api/itineraries/published?page=1&pageSize=2")))
                .Content.ReadFromJsonAsync<List<ItineraryDTO>>())!;
            var page2 = (await (await Client.SendAsync(
                Request(HttpMethod.Get, "/api/itineraries/published?page=2&pageSize=2")))
                .Content.ReadFromJsonAsync<List<ItineraryDTO>>())!;
            Assert.Equal(2, page1.Count);
            Assert.Single(page2);
            Assert.Empty(page1.Select(i => i.Id).Intersect(page2.Select(i => i.Id)));

            // Invalid pagination -> 400 Bad Request
            Assert.Equal(HttpStatusCode.BadRequest,
                (await Client.SendAsync(Request(HttpMethod.Get, "/api/itineraries/published?page=0"))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await Client.SendAsync(Request(HttpMethod.Get, "/api/itineraries/published?pageSize=101"))).StatusCode);
        }

        [Fact]
        public async Task GetPublished_PreservesReorderedStopIdsAndSegments_AndHidesDraftsById_AC02_AC04()
        {
            var draft = (await (await Client.SendAsync(Request(HttpMethod.Post, "/api/itineraries/create", AppRoles.Editor,
                new CreateItineraryDTO
                {
                    Title = "Ordered Route",
                    Description = "3 stops reordered",
                    Theme = "History",
                    GeographicArea = "Rome"
                }))).Content.ReadFromJsonAsync<ItineraryDTO>())!;

            var s1 = (await (await Client.SendAsync(Request(HttpMethod.Post, $"/api/itineraries/{draft.Id}/stops", AppRoles.Editor,
                new StopRequestDTO { Name = "S1", Description = "d", Latitude = 41.8902, Longitude = 12.4922, Address = "A1" })))
                .Content.ReadFromJsonAsync<StopDTO>())!;
            var s2 = (await (await Client.SendAsync(Request(HttpMethod.Post, $"/api/itineraries/{draft.Id}/stops", AppRoles.Editor,
                new StopRequestDTO { Name = "S2", Description = "d", Latitude = 41.8986, Longitude = 12.4769, Address = "A2" })))
                .Content.ReadFromJsonAsync<StopDTO>())!;
            var s3 = (await (await Client.SendAsync(Request(HttpMethod.Post, $"/api/itineraries/{draft.Id}/stops", AppRoles.Editor,
                new StopRequestDTO { Name = "S3", Description = "d", Latitude = 41.9009, Longitude = 12.4833, Address = "A3" })))
                .Content.ReadFromJsonAsync<StopDTO>())!;

            await Client.SendAsync(Request(HttpMethod.Patch, $"/api/itineraries/{draft.Id}/stops/reorder", AppRoles.Editor,
                new ReorderStopsDTO { StopIds = new List<int> { s3.Id, s1.Id, s2.Id } }));

            // While still DRAFT, unauthenticated GET by id returns 404
            Assert.Equal(HttpStatusCode.NotFound,
                (await Client.SendAsync(Request(HttpMethod.Get, $"/api/itineraries/{draft.Id}"))).StatusCode);

            // Publish and verify ordered stop IDs & segments in catalog
            await Client.SendAsync(Request(HttpMethod.Patch, $"/api/itineraries/{draft.Id}/publish", AppRoles.Editor));

            var catalog = (await (await Client.SendAsync(Request(HttpMethod.Get, "/api/itineraries/published", AppRoles.Viewer)))
                .Content.ReadFromJsonAsync<List<ItineraryDTO>>())!;
            var published = Assert.Single(catalog);
            Assert.Equal(new[] { s3.Id, s1.Id, s2.Id }, published.Stops);
            Assert.Equal(2, published.Segments.Count);
            Assert.Equal((s3.Id, s1.Id), (published.Segments[0].FromStopId, published.Segments[0].ToStopId));
            Assert.Equal((s1.Id, s2.Id), (published.Segments[1].FromStopId, published.Segments[1].ToStopId));
        }
    }
}
