using System.Net;
using System.Net.Http.Json;
using System.Text;
using InteractiveItinerary.DTO;
using InteractiveItinerary.Entities;
using InteractiveItinerary.Repositories;
using InteractiveItinerary.Security;
using InteractiveItinerary.Services;

namespace InteractiveItinerary.Tests
{
    public class OwnershipAndSegmentsTests : ApiIntegrationTestBase
    {
        private static HttpRequestMessage RequestWithUser(
            HttpMethod method,
            string url,
            string role,
            int userId,
            object? body = null)
        {
            var req = Request(method, url, role, body);
            req.Headers.Add(HeaderRoleAuthHandler.UserIdHeaderName, userId.ToString());
            return req;
        }

        [Fact]
        public async Task EditorOwnership_EnforcedOnCreateAndMutations_US01_US02()
        {
            // Editor 1 creates a draft
            var createResp = await Client.SendAsync(RequestWithUser(HttpMethod.Post, "/api/itineraries/create",
                AppRoles.Editor, 1, new CreateItineraryDTO
                {
                    Title = "Editor 1 Route",
                    Description = "Owned by editor 1",
                    Theme = "Art",
                    GeographicArea = "Rome"
                }));
            Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
            var draft = (await createResp.Content.ReadFromJsonAsync<ItineraryDTO>())!;
            Assert.Equal(1, draft.EditorId);

            // Editor 1 adds a stop
            var stopResp = await Client.SendAsync(RequestWithUser(HttpMethod.Post, $"/api/itineraries/{draft.Id}/stops",
                AppRoles.Editor, 1, new StopRequestDTO
                {
                    Name = "Stop 1",
                    Description = "d",
                    Latitude = 41.9,
                    Longitude = 12.5,
                    Address = "Addr 1"
                }));
            var stop = (await stopResp.Content.ReadFromJsonAsync<StopDTO>())!;

            // Editor 2 cannot view Editor 1's DRAFT (404) or mutate it (403)
            Assert.Equal(HttpStatusCode.NotFound,
                (await Client.SendAsync(RequestWithUser(HttpMethod.Get, $"/api/itineraries/{draft.Id}", AppRoles.Editor, 2))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await Client.SendAsync(RequestWithUser(HttpMethod.Post, $"/api/itineraries/{draft.Id}/stops", AppRoles.Editor, 2,
                    new StopRequestDTO { Name = "X", Description = "d", Latitude = 41.91, Longitude = 12.51, Address = "A" }))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await Client.SendAsync(RequestWithUser(HttpMethod.Put, $"/api/itineraries/{draft.Id}/stops/{stop.Id}", AppRoles.Editor, 2,
                    new StopRequestDTO { Name = "X", Description = "d", Latitude = 41.9, Longitude = 12.5, Address = "A" }))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await Client.SendAsync(RequestWithUser(HttpMethod.Delete, $"/api/itineraries/{draft.Id}/stops/{stop.Id}", AppRoles.Editor, 2))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await Client.SendAsync(RequestWithUser(HttpMethod.Patch, $"/api/itineraries/{draft.Id}/stops/reorder", AppRoles.Editor, 2,
                    new ReorderStopsDTO { StopIds = new List<int> { stop.Id } }))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await Client.SendAsync(RequestWithUser(HttpMethod.Patch, $"/api/itineraries/{draft.Id}/publish", AppRoles.Editor, 2))).StatusCode);
        }

        [Fact]
        public async Task Segments_RecalculatedOnAddReorderAndRemove_US03()
        {
            var draft = (await (await Client.SendAsync(RequestWithUser(HttpMethod.Post, "/api/itineraries/create",
                AppRoles.Editor, 1, new CreateItineraryDTO
                {
                    Title = "Segment Walk",
                    Description = "3 stops",
                    Theme = "History",
                    GeographicArea = "Rome"
                }))).Content.ReadFromJsonAsync<ItineraryDTO>())!;

            var s1 = (await (await Client.SendAsync(RequestWithUser(HttpMethod.Post, $"/api/itineraries/{draft.Id}/stops",
                AppRoles.Editor, 1, new StopRequestDTO { Name = "S1", Description = "d", Latitude = 41.8902, Longitude = 12.4922, Address = "A1" })))
                .Content.ReadFromJsonAsync<StopDTO>())!;
            var s2 = (await (await Client.SendAsync(RequestWithUser(HttpMethod.Post, $"/api/itineraries/{draft.Id}/stops",
                AppRoles.Editor, 1, new StopRequestDTO { Name = "S2", Description = "d", Latitude = 41.8986, Longitude = 12.4769, Address = "A2" })))
                .Content.ReadFromJsonAsync<StopDTO>())!;
            var s3 = (await (await Client.SendAsync(RequestWithUser(HttpMethod.Post, $"/api/itineraries/{draft.Id}/stops",
                AppRoles.Editor, 1, new StopRequestDTO { Name = "S3", Description = "d", Latitude = 41.9009, Longitude = 12.4833, Address = "A3" })))
                .Content.ReadFromJsonAsync<StopDTO>())!;

            // 3 stops -> 2 segments: S1->S2, S2->S3
            var segs1 = await (await Client.SendAsync(RequestWithUser(HttpMethod.Get, $"/api/itineraries/{draft.Id}/segments", AppRoles.Editor, 1)))
                .Content.ReadFromJsonAsync<List<SegmentDTO>>();
            Assert.NotNull(segs1);
            Assert.Equal(2, segs1.Count);
            Assert.Equal((s1.Id, s2.Id), (segs1[0].FromStopId, segs1[0].ToStopId));
            Assert.Equal((s2.Id, s3.Id), (segs1[1].FromStopId, segs1[1].ToStopId));
            Assert.True(segs1.All(s => s.DistanceMeters > 0 && s.DurationSeconds > 0 && !string.IsNullOrEmpty(s.Polyline)));

            // Reorder [S3, S1, S2] -> segments: S3->S1, S1->S2
            await Client.SendAsync(RequestWithUser(HttpMethod.Patch, $"/api/itineraries/{draft.Id}/stops/reorder",
                AppRoles.Editor, 1, new ReorderStopsDTO { StopIds = new List<int> { s3.Id, s1.Id, s2.Id } }));
            var segs2 = await (await Client.SendAsync(RequestWithUser(HttpMethod.Get, $"/api/itineraries/{draft.Id}/segments", AppRoles.Editor, 1)))
                .Content.ReadFromJsonAsync<List<SegmentDTO>>();
            Assert.Equal(2, segs2!.Count);
            Assert.Equal((s3.Id, s1.Id), (segs2[0].FromStopId, segs2[0].ToStopId));
            Assert.Equal((s1.Id, s2.Id), (segs2[1].FromStopId, segs2[1].ToStopId));

            // Remove S1 -> 1 segment: S3->S2
            await Client.SendAsync(RequestWithUser(HttpMethod.Delete, $"/api/itineraries/{draft.Id}/stops/{s1.Id}", AppRoles.Editor, 1));
            var segs3 = await (await Client.SendAsync(RequestWithUser(HttpMethod.Get, $"/api/itineraries/{draft.Id}/segments", AppRoles.Editor, 1)))
                .Content.ReadFromJsonAsync<List<SegmentDTO>>();
            Assert.Single(segs3!);
            Assert.Equal((s3.Id, s2.Id), (segs3![0].FromStopId, segs3[0].ToStopId));
        }

        [Fact]
        public async Task OsrmSegmentRouter_ParsesOsrmResponse_AndFallsBackWhenUnavailable_US03()
        {
            var okHandler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "{\"code\":\"Ok\",\"routes\":[{\"distance\":1450.5,\"duration\":1020.2,\"geometry\":\"abc_polyline\"}]}",
                    Encoding.UTF8,
                    "application/json")
            });
            var okRouter = new OsrmSegmentRouter(new HttpClient(okHandler) { BaseAddress = new Uri("https://router.project-osrm.org/") });
            var from = new Location(41.8902, 12.4922, "A");
            var to = new Location(41.8986, 12.4769, "B");

            var osrmResult = await okRouter.CalculateSegmentAsync(from, to);
            Assert.False(osrmResult.IsEstimatedFallback);
            Assert.Equal(1450.5, osrmResult.DistanceMeters);
            Assert.Equal(1020.2, osrmResult.DurationSeconds);
            Assert.Equal("abc_polyline", osrmResult.Polyline);

            var failHandler = new StubHttpHandler(_ => throw new HttpRequestException("Offline"));
            var failRouter = new OsrmSegmentRouter(new HttpClient(failHandler) { BaseAddress = new Uri("https://router.project-osrm.org/") });
            var fallback = await failRouter.CalculateSegmentAsync(from, to);
            Assert.True(fallback.IsEstimatedFallback);
            Assert.True(fallback.DistanceMeters > 0);
            Assert.True(fallback.DurationSeconds > 0);
        }

        private sealed class StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                => Task.FromResult(responder(request));
        }
    }
}
