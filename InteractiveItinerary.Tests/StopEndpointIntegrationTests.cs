using System.Net;
using System.Net.Http.Json;
using InteractiveItinerary.DTO;
using InteractiveItinerary.Security;

namespace InteractiveItinerary.Tests
{
    public class StopEndpointIntegrationTests : ApiIntegrationTestBase
    {
        [Fact]
        public async Task PostAndPutStops_EndToEnd_PersistsChangesAndEnforcesStopMembership()
        {
            var d1 = (await (await Client.SendAsync(Request(HttpMethod.Post, "/api/itineraries/create", AppRoles.Editor,
                new CreateItineraryDTO { Title = "Draft 1", Theme = "Art", Description = "Desc", GeographicArea = "Italy" }))).Content.ReadFromJsonAsync<ItineraryDTO>())!;
            var d2 = (await (await Client.SendAsync(Request(HttpMethod.Post, "/api/itineraries/create", AppRoles.Editor,
                new CreateItineraryDTO { Title = "Draft 2", Theme = "History", Description = "Desc", GeographicArea = "Italy" }))).Content.ReadFromJsonAsync<ItineraryDTO>())!;

            // POST stop to Draft 1
            var postResp = await Client.SendAsync(Request(HttpMethod.Post, $"/api/itineraries/{d1.Id}/stops", AppRoles.Editor,
                new StopRequestDTO
                {
                    Name = "Pantheon",
                    Description = "Ancient temple",
                    Latitude = 41.8986,
                    Longitude = 12.4769,
                    Address = "Piazza della Rotonda"
                }));
            Assert.Equal(HttpStatusCode.Created, postResp.StatusCode);
            var createdStop = (await postResp.Content.ReadFromJsonAsync<StopDTO>())!;
            Assert.Equal($"/api/itineraries/{d1.Id}/stops/{createdStop.Id}", postResp.Headers.Location?.AbsolutePath);

            // Verify persisted via GET
            var getAfterPost = await Client.SendAsync(Request(HttpMethod.Get, $"/api/itineraries/{d1.Id}/stops/{createdStop.Id}", AppRoles.Editor));
            Assert.Equal(HttpStatusCode.OK, getAfterPost.StatusCode);
            Assert.Equal("Pantheon", (await getAfterPost.Content.ReadFromJsonAsync<StopDTO>())!.Name);

            // PUT editing that stop via Draft 2 (does not own/contain the stop) -> 404 NotFound
            var wrongOwnerPut = await Client.SendAsync(Request(HttpMethod.Put, $"/api/itineraries/{d2.Id}/stops/{createdStop.Id}", AppRoles.Editor,
                new StopRequestDTO
                {
                    Name = "Hijacked",
                    Description = "Nope",
                    Latitude = 41.9,
                    Longitude = 12.5,
                    Address = "Nowhere"
                }));
            Assert.Equal(HttpStatusCode.NotFound, wrongOwnerPut.StatusCode);

            // PUT editing that stop via Draft 1 -> 200 OK & persisted
            var putResp = await Client.SendAsync(Request(HttpMethod.Put, $"/api/itineraries/{d1.Id}/stops/{createdStop.Id}", AppRoles.Editor,
                new StopRequestDTO
                {
                    Name = "Pantheon (Updated)",
                    Description = "Updated description",
                    Latitude = 41.8987,
                    Longitude = 12.4768,
                    Address = "Piazza della Rotonda, Rome"
                }));
            Assert.Equal(HttpStatusCode.OK, putResp.StatusCode);

            var getAfterPut = await Client.SendAsync(Request(HttpMethod.Get, $"/api/itineraries/{d1.Id}/stops/{createdStop.Id}", AppRoles.Editor));
            var reloaded = (await getAfterPut.Content.ReadFromJsonAsync<StopDTO>())!;
            Assert.Equal("Pantheon (Updated)", reloaded.Name);
            Assert.Equal(41.8987, reloaded.Latitude);
        }

        [Fact]
        public async Task PostAndPutStops_EnforcesRoleAndCoordinateValidationOverHttp()
        {
            var draft = (await (await Client.SendAsync(Request(HttpMethod.Post, "/api/itineraries/create", AppRoles.Editor,
                new CreateItineraryDTO { Title = "Auth Test", Theme = "Art", Description = "Desc", GeographicArea = "Italy" }))).Content.ReadFromJsonAsync<ItineraryDTO>())!;

            var validStop = new StopRequestDTO
            {
                Name = "Valid",
                Description = "d",
                Latitude = 41.9,
                Longitude = 12.5,
                Address = "Addr"
            };

            // Unauthenticated -> 401
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await Client.SendAsync(Request(HttpMethod.Post, $"/api/itineraries/{draft.Id}/stops", body: validStop))).StatusCode);

            // Viewer -> 403 Forbidden
            var viewerPost = await Client.SendAsync(Request(HttpMethod.Post, $"/api/itineraries/{draft.Id}/stops", AppRoles.Viewer, validStop));
            Assert.Equal(HttpStatusCode.Forbidden, viewerPost.StatusCode);

            // Create stop as Editor, then test Viewer PUT -> 403 and out-of-bounds PUT -> 400
            var createdStop = (await (await Client.SendAsync(
                Request(HttpMethod.Post, $"/api/itineraries/{draft.Id}/stops", AppRoles.Editor, validStop)))
                .Content.ReadFromJsonAsync<StopDTO>())!;

            Assert.Equal(HttpStatusCode.Forbidden,
                (await Client.SendAsync(Request(HttpMethod.Put, $"/api/itineraries/{draft.Id}/stops/{createdStop.Id}", AppRoles.Viewer, validStop))).StatusCode);

            var badCoords = new StopRequestDTO { Name = "Bad", Description = "d", Latitude = 95, Longitude = 12.5, Address = "Addr" };
            Assert.Equal(HttpStatusCode.BadRequest,
                (await Client.SendAsync(Request(HttpMethod.Post, $"/api/itineraries/{draft.Id}/stops", AppRoles.Editor, badCoords))).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest,
                (await Client.SendAsync(Request(HttpMethod.Put, $"/api/itineraries/{draft.Id}/stops/{createdStop.Id}", AppRoles.Editor, badCoords))).StatusCode);
        }
    }
}
