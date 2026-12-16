using System.Net;
using System.Net.Http.Json;
using InteractiveItinerary.DTO;
using InteractiveItinerary.Entities;
using InteractiveItinerary.Repositories;
using InteractiveItinerary.Security;

namespace InteractiveItinerary.Tests
{
    /// <summary>US07 — TestServer integration tests for POST /api/itineraries/{id}/experiences.</summary>
    public class ExperienceEndpointTests : ApiIntegrationTestBase
    {
        private static HttpRequestMessage ProposeRequest(
            int itineraryId,
            object? body,
            string? role = AppRoles.Operator,
            int? userId = null)
        {
            var req = Request(HttpMethod.Post, $"/api/itineraries/{itineraryId}/experiences", role, body);
            if (userId is not null)
                req.Headers.Add(HeaderRoleAuthHandler.UserIdHeaderName, userId.Value.ToString());
            return req;
        }

        private async Task<(int ItineraryId, int Stop1Id, int Stop2Id, int Stop3Id)> SeedItineraryAsync(
            ItineraryStatus status,
            bool openParticipation)
        {
            using var ctx = Db.CreateContext();
            var s1 = TestSqliteDb.MakeStop("Colosseum", 41.8902, 12.4922);
            var s2 = TestSqliteDb.MakeStop("Roman Forum", 41.8925, 12.4853);
            var s3 = TestSqliteDb.MakeStop("Pantheon", 41.8986, 12.4769);

            var itinerary = new Itinerary
            {
                Title = "Rome Center",
                Description = "Walk through Rome",
                Theme = "History",
                GeographicArea = "Rome",
                EditorId = 1,
                Stops = { s1, s2, s3 }
            };

            if (status == ItineraryStatus.PUBLISHED)
            {
                itinerary.Publish();
                if (openParticipation)
                    itinerary.OpenParticipation();
            }

            var saved = await new ItineraryRepository(ctx).AddAsync(itinerary);
            return (saved.Id, s1.Id, s2.Id, s3.Id);
        }

        private static ProposeExperienceDTO ValidDto(int fromStopId, int toStopId) => new()
        {
            FromStopId = fromStopId,
            ToStopId = toStopId,
            Title = "Artisan Workshop",
            Description = "Hands-on leather craft demo",
            Latitude = 41.8915,
            Longitude = 12.4888,
            Address = "Via dei Fori Imperiali 5",
            PriceIndication = 18.00m
        };

        [Fact]
        public async Task PostExperience_ValidProposalOnOpenPublishedItinerary_Returns201AndPersistsPending()
        {
            var (itineraryId, s1Id, s2Id, _) = await SeedItineraryAsync(ItineraryStatus.PUBLISHED, openParticipation: true);

            var resp = await Client.SendAsync(ProposeRequest(itineraryId, ValidDto(s1Id, s2Id), userId: 77));
            Assert.Equal(HttpStatusCode.Created, resp.StatusCode);

            var dto = (await resp.Content.ReadFromJsonAsync<ExperienceDTO>())!;
            Assert.Equal(itineraryId, dto.ItineraryId);
            Assert.Equal(s1Id, dto.FromStopId);
            Assert.Equal(s2Id, dto.ToStopId);
            Assert.Equal(77, dto.OperatorId);
            Assert.Equal("PENDING", dto.Status);
            Assert.Equal(18.00m, dto.PriceIndication);
            Assert.Equal("Via dei Fori Imperiali 5", dto.Location.Address);
            Assert.True(dto.DetourDurationSeconds >= 0);

            using var ctx = Db.CreateContext();
            var persisted = await new ExperienceRepository(ctx).GetByIdAsync(dto.Id);
            Assert.NotNull(persisted);
            Assert.Equal(ExperienceStatus.PENDING, persisted.Status);
            Assert.Equal(77, persisted.OperatorId);
            Assert.False(persisted.IsSelectableByTourist);
        }

        [Fact]
        public async Task PostExperience_NonConsecutiveOrForeignStops_Returns400()
        {
            var (itineraryId, s1Id, s2Id, s3Id) = await SeedItineraryAsync(ItineraryStatus.PUBLISHED, openParticipation: true);
            var (_, otherS1Id, otherS2Id, _) = await SeedItineraryAsync(ItineraryStatus.PUBLISHED, openParticipation: true);

            // Skipping Stop 2 (s1 -> s3)
            var skippedResp = await Client.SendAsync(ProposeRequest(itineraryId, ValidDto(s1Id, s3Id)));
            Assert.Equal(HttpStatusCode.BadRequest, skippedResp.StatusCode);

            // Reversed order (s2 -> s1)
            var reversedResp = await Client.SendAsync(ProposeRequest(itineraryId, ValidDto(s2Id, s1Id)));
            Assert.Equal(HttpStatusCode.BadRequest, reversedResp.StatusCode);

            // Stops belonging to another itinerary
            var foreignResp = await Client.SendAsync(ProposeRequest(itineraryId, ValidDto(otherS1Id, otherS2Id)));
            Assert.Equal(HttpStatusCode.BadRequest, foreignResp.StatusCode);
        }

        [Fact]
        public async Task PostExperience_MissingMandatoryFields_Returns400WithAllErrors()
        {
            var (itineraryId, _, _, _) = await SeedItineraryAsync(ItineraryStatus.PUBLISHED, openParticipation: true);

            var resp = await Client.SendAsync(ProposeRequest(itineraryId, new ProposeExperienceDTO
            {
                Title = "",
                PriceIndication = -1m
            }));

            Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
            var body = (await resp.Content.ReadFromJsonAsync<ApiErrorResponse>())!;
            Assert.Equal("ValidationError", body.Error);
            Assert.NotNull(body.Errors);
            Assert.True(body.Errors!.TryGetValue("experience", out var errors));
            Assert.Contains(errors, e => e.Contains("Title", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(errors, e => e.Contains("Description", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(errors, e => e.Contains("PriceIndication", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public async Task PostExperience_DraftOrClosedItinerary_Returns409Conflict()
        {
            var (draftId, d1Id, d2Id, _) = await SeedItineraryAsync(ItineraryStatus.DRAFT, openParticipation: false);
            var (closedId, c1Id, c2Id, _) = await SeedItineraryAsync(ItineraryStatus.PUBLISHED, openParticipation: false);

            var draftResp = await Client.SendAsync(ProposeRequest(draftId, ValidDto(d1Id, d2Id)));
            Assert.Equal(HttpStatusCode.Conflict, draftResp.StatusCode);

            var closedResp = await Client.SendAsync(ProposeRequest(closedId, ValidDto(c1Id, c2Id)));
            Assert.Equal(HttpStatusCode.Conflict, closedResp.StatusCode);
        }

        [Fact]
        public async Task PostExperience_AuthAndRoleChecks_Return401And403()
        {
            var (itineraryId, s1Id, s2Id, _) = await SeedItineraryAsync(ItineraryStatus.PUBLISHED, openParticipation: true);

            var unauth = await Client.SendAsync(ProposeRequest(itineraryId, ValidDto(s1Id, s2Id), role: null));
            Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

            var editorResp = await Client.SendAsync(ProposeRequest(itineraryId, ValidDto(s1Id, s2Id), role: AppRoles.Editor));
            Assert.Equal(HttpStatusCode.Forbidden, editorResp.StatusCode);

            var viewerResp = await Client.SendAsync(ProposeRequest(itineraryId, ValidDto(s1Id, s2Id), role: AppRoles.Viewer));
            Assert.Equal(HttpStatusCode.Forbidden, viewerResp.StatusCode);
        }

        [Fact]
        public async Task PostExperience_NonExistentItinerary_Returns404()
        {
            var resp = await Client.SendAsync(ProposeRequest(99999, ValidDto(1, 2)));
            Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        }
    }
}
