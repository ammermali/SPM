using System.Net;
using System.Net.Http.Json;
using InteractiveItinerary.DTO;
using InteractiveItinerary.Entities;
using InteractiveItinerary.Security;

namespace InteractiveItinerary.Tests
{
    public class PublishEndpointIntegrationTests : ApiIntegrationTestBase
    {
        [Fact]
        public async Task PatchPublish_EndToEnd_PublishesAndLocksAllEditEndpointsWith409()
        {
            // 1. Create draft
            var createResp = await Client.SendAsync(Request(HttpMethod.Post, "/api/itineraries/create", AppRoles.Editor,
                new CreateItineraryDTO { Title = "Naples Food", Theme = "Food", Description = "Tour", GeographicArea = "Naples" }));
            Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
            var draft = (await createResp.Content.ReadFromJsonAsync<ItineraryDTO>())!;

            // 2. Add 2 stops
            var s1Resp = await Client.SendAsync(Request(HttpMethod.Post, $"/api/itineraries/{draft.Id}/stops", AppRoles.Editor,
                new StopRequestDTO { Name = "Stop 1", Description = "d1", Latitude = 40.85, Longitude = 14.26, Address = "Addr 1" }));
            Assert.Equal(HttpStatusCode.Created, s1Resp.StatusCode);
            var s1 = (await s1Resp.Content.ReadFromJsonAsync<StopDTO>())!;

            var s2Resp = await Client.SendAsync(Request(HttpMethod.Post, $"/api/itineraries/{draft.Id}/stops", AppRoles.Editor,
                new StopRequestDTO { Name = "Stop 2", Description = "d2", Latitude = 40.84, Longitude = 14.25, Address = "Addr 2" }));
            Assert.Equal(HttpStatusCode.Created, s2Resp.StatusCode);
            var s2 = (await s2Resp.Content.ReadFromJsonAsync<StopDTO>())!;

            // 3. Reorder [s2, s1]
            var reorderResp = await Client.SendAsync(Request(HttpMethod.Patch, $"/api/itineraries/{draft.Id}/stops/reorder", AppRoles.Editor,
                new ReorderStopsDTO { StopIds = new List<int> { s2.Id, s1.Id } }));
            Assert.Equal(HttpStatusCode.OK, reorderResp.StatusCode);

            // 4. Publish
            var publishResp = await Client.SendAsync(Request(HttpMethod.Patch, $"/api/itineraries/{draft.Id}/publish", AppRoles.Editor));
            Assert.Equal(HttpStatusCode.OK, publishResp.StatusCode);
            var published = (await publishResp.Content.ReadFromJsonAsync<ItineraryDTO>())!;
            Assert.Equal(ItineraryStatus.PUBLISHED, published.Status);
            Assert.NotNull(published.PublishedAt);
            Assert.Equal(new[] { s2.Id, s1.Id }, published.Stops);

            // 5. All write operations on the published itinerary are locked with 409 Conflict
            var addAfter = await Client.SendAsync(Request(HttpMethod.Post, $"/api/itineraries/{draft.Id}/stops", AppRoles.Editor,
                new StopRequestDTO { Name = "Stop 3", Description = "d3", Latitude = 40.86, Longitude = 14.27, Address = "Addr 3" }));
            Assert.Equal(HttpStatusCode.Conflict, addAfter.StatusCode);

            var editAfter = await Client.SendAsync(Request(HttpMethod.Put, $"/api/itineraries/{draft.Id}/stops/{s1.Id}", AppRoles.Editor,
                new StopRequestDTO { Name = "Edited", Description = "d1", Latitude = 40.85, Longitude = 14.26, Address = "Addr 1" }));
            Assert.Equal(HttpStatusCode.Conflict, editAfter.StatusCode);

            var deleteAfter = await Client.SendAsync(Request(HttpMethod.Delete, $"/api/itineraries/{draft.Id}/stops/{s1.Id}", AppRoles.Editor));
            Assert.Equal(HttpStatusCode.Conflict, deleteAfter.StatusCode);

            var reorderAfter = await Client.SendAsync(Request(HttpMethod.Patch, $"/api/itineraries/{draft.Id}/stops/reorder", AppRoles.Editor,
                new ReorderStopsDTO { StopIds = new List<int> { s1.Id, s2.Id } }));
            Assert.Equal(HttpStatusCode.Conflict, reorderAfter.StatusCode);

            var republish = await Client.SendAsync(Request(HttpMethod.Patch, $"/api/itineraries/{draft.Id}/publish", AppRoles.Editor));
            Assert.Equal(HttpStatusCode.Conflict, republish.StatusCode);

            // 6. Public GET (no role header) succeeds with ordered stops
            var publicGet = await Client.SendAsync(Request(HttpMethod.Get, $"/api/itineraries/{draft.Id}"));
            Assert.Equal(HttpStatusCode.OK, publicGet.StatusCode);
            var publicDto = (await publicGet.Content.ReadFromJsonAsync<ItineraryDTO>())!;
            Assert.Equal(new[] { s2.Id, s1.Id }, publicDto.Stops);
        }

        [Fact]
        public async Task PatchPublish_EnforcesAuthAndPreconditionsOverHttp()
        {
            var createResp = await Client.SendAsync(Request(HttpMethod.Post, "/api/itineraries/create", AppRoles.Editor,
                new CreateItineraryDTO { Title = "Empty", Theme = "Art", Description = "Desc", GeographicArea = "Italy" }));
            var draft = (await createResp.Content.ReadFromJsonAsync<ItineraryDTO>())!;

            // Unauthenticated -> 401
            var unauth = await Client.SendAsync(Request(HttpMethod.Patch, $"/api/itineraries/{draft.Id}/publish"));
            Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

            // Viewer -> 403 with structured ApiErrorResponse
            var forbidden = await Client.SendAsync(Request(HttpMethod.Patch, $"/api/itineraries/{draft.Id}/publish", AppRoles.Viewer));
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
            var forbiddenBody = await forbidden.Content.ReadFromJsonAsync<ApiErrorResponse>();
            Assert.Equal("Forbidden", forbiddenBody?.Error);

            // Missing -> 404
            var notFound = await Client.SendAsync(Request(HttpMethod.Patch, "/api/itineraries/99999/publish", AppRoles.Editor));
            Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);

            // Incomplete draft (< 2 stops) -> 400
            var badReq = await Client.SendAsync(Request(HttpMethod.Patch, $"/api/itineraries/{draft.Id}/publish", AppRoles.Editor));
            Assert.Equal(HttpStatusCode.BadRequest, badReq.StatusCode);
        }

        [Fact]
        public async Task GetPublished_AllowsAnonymous_FiltersAndPaginates_AndRejectsInvalidPaging()
        {
            // Create 2 drafts, publish 1
            var d1 = (await (await Client.SendAsync(Request(HttpMethod.Post, "/api/itineraries/create", AppRoles.Editor,
                new CreateItineraryDTO { Title = "Pub Rome", Theme = "History", Description = "Walk", GeographicArea = "Rome" })))
                .Content.ReadFromJsonAsync<ItineraryDTO>())!;
            await Client.SendAsync(Request(HttpMethod.Post, $"/api/itineraries/{d1.Id}/stops", AppRoles.Editor,
                new StopRequestDTO { Name = "S1", Description = "d", Latitude = 41.91, Longitude = 12.51, Address = "A1" }));
            await Client.SendAsync(Request(HttpMethod.Post, $"/api/itineraries/{d1.Id}/stops", AppRoles.Editor,
                new StopRequestDTO { Name = "S2", Description = "d", Latitude = 41.92, Longitude = 12.52, Address = "A2" }));
            await Client.SendAsync(Request(HttpMethod.Patch, $"/api/itineraries/{d1.Id}/publish", AppRoles.Editor));

            await Client.SendAsync(Request(HttpMethod.Post, "/api/itineraries/create", AppRoles.Editor,
                new CreateItineraryDTO { Title = "Still Draft", Theme = "History", Description = "Walk", GeographicArea = "Rome" }));

            // Unauthenticated GET /api/itineraries/published -> 200 OK, only published returned
            var resp = await Client.SendAsync(Request(HttpMethod.Get, "/api/itineraries/published?theme=history&geographicArea=Rome&page=1&pageSize=10"));
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
            var list = await resp.Content.ReadFromJsonAsync<List<ItineraryDTO>>();
            Assert.NotNull(list);
            Assert.Single(list);
            Assert.Equal("Pub Rome", list[0].Title);
            Assert.Single(list[0].Segments);

            // Invalid page -> 400 Bad Request
            var badPage = await Client.SendAsync(Request(HttpMethod.Get, "/api/itineraries/published?page=0"));
            Assert.Equal(HttpStatusCode.BadRequest, badPage.StatusCode);
        }
    }
}
