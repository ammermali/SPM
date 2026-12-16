using System.Net;
using System.Net.Http.Json;
using System.Text;
using InteractiveItinerary.DTO;
using InteractiveItinerary.Entities;
using InteractiveItinerary.Events;
using InteractiveItinerary.Repositories;
using InteractiveItinerary.Security;
using Microsoft.Extensions.DependencyInjection;

namespace InteractiveItinerary.Tests
{
    /// <summary>US06 — TestServer integration tests for PATCH /api/itineraries/{id}/participation.</summary>
    public class ItineraryParticipationEndpointTests : ApiIntegrationTestBase
    {
        // Field initializers run before the base constructor, so the observer exists when services are configured.
        private readonly RecordingParticipationObserver _observer = new();

        protected override void ConfigureAdditionalServices(IServiceCollection services)
            => services.AddSingleton<IItineraryParticipationObserver>(_observer);

        private static HttpRequestMessage Participation(int id, object? body, string? role = AppRoles.Editor, int? userId = null)
        {
            var req = Request(HttpMethod.Patch, $"/api/itineraries/{id}/participation", role, body);
            if (userId is not null)
                req.Headers.Add(HeaderRoleAuthHandler.UserIdHeaderName, userId.Value.ToString());
            return req;
        }

        private async Task<int> SeedAsync(ItineraryStatus status, int editorId = 1)
        {
            using var ctx = Db.CreateContext();
            var saved = await new ItineraryRepository(ctx).AddAsync(new Itinerary
            {
                Title = "Participation Tour",
                Description = "Tour description",
                Theme = "Culture",
                GeographicArea = "Rome",
                EditorId = editorId,
                Status = status
            });
            return saved.Id;
        }

        private async Task<Itinerary> LoadAsync(int id)
        {
            using var ctx = Db.CreateContext();
            return (await new ItineraryRepository(ctx).GetByIdAsync(id))!;
        }

        [Fact]
        public async Task Patch_OpenThenClose_AsOwningEditor_Returns200PersistsAndKeepsPublished()
        {
            var id = await SeedAsync(ItineraryStatus.PUBLISHED, editorId: 4);
            var publishedAt = (await LoadAsync(id)).PublishedAt;

            // AC01 / AC05: owning editor opens participation.
            var openResp = await Client.SendAsync(Participation(id, new { isOpen = true }, userId: 4));
            Assert.Equal(HttpStatusCode.OK, openResp.StatusCode);
            var opened = (await openResp.Content.ReadFromJsonAsync<ItineraryDTO>())!;
            Assert.Equal(ParticipationStatus.OPEN, opened.ParticipationStatus);
            Assert.True(opened.IsOpenForParticipation);
            Assert.Equal(ItineraryStatus.PUBLISHED, opened.Status);

            var persistedOpen = await LoadAsync(id);
            Assert.Equal(ParticipationStatus.OPEN, persistedOpen.ParticipationStatus);
            Assert.True(persistedOpen.CanAcceptProposals); // AC02

            var evt = Assert.Single(_observer.Received);
            Assert.Equal(id, evt.ItineraryId);
            Assert.Equal(4, evt.EditorId);

            // Public read exposes participation status to clients.
            var publicGet = await Client.SendAsync(Request(HttpMethod.Get, $"/api/itineraries/{id}"));
            var publicDto = (await publicGet.Content.ReadFromJsonAsync<ItineraryDTO>())!;
            Assert.True(publicDto.IsOpenForParticipation);

            // AC03 / AC04: closing keeps the itinerary PUBLISHED and emits no event.
            var closeResp = await Client.SendAsync(Participation(id, new { isOpen = false }, userId: 4));
            Assert.Equal(HttpStatusCode.OK, closeResp.StatusCode);
            var closed = (await closeResp.Content.ReadFromJsonAsync<ItineraryDTO>())!;
            Assert.Equal(ParticipationStatus.CLOSED, closed.ParticipationStatus);
            Assert.False(closed.IsOpenForParticipation);
            Assert.Equal(ItineraryStatus.PUBLISHED, closed.Status);

            var persistedClosed = await LoadAsync(id);
            Assert.Equal(ParticipationStatus.CLOSED, persistedClosed.ParticipationStatus);
            Assert.Equal(ItineraryStatus.PUBLISHED, persistedClosed.Status);
            Assert.Equal(publishedAt, persistedClosed.PublishedAt);
            Assert.False(persistedClosed.CanAcceptProposals);

            Assert.Single(_observer.Received);

            // AC06: audit trail preserves editor, date and time for both transitions.
            using var verifyCtx = Db.CreateContext();
            var history = await new ItineraryRepository(verifyCtx).GetParticipationHistoryAsync(id);
            Assert.Equal(2, history.Count);
            Assert.Equal(4, history[0].EditorId);
            Assert.Equal(ParticipationStatus.CLOSED, history[0].PreviousStatus);
            Assert.Equal(ParticipationStatus.OPEN, history[0].NewStatus);
            Assert.Equal(DateTimeKind.Utc, history[0].ChangedAtUtc.Kind);

            Assert.Equal(4, history[1].EditorId);
            Assert.Equal(ParticipationStatus.OPEN, history[1].PreviousStatus);
            Assert.Equal(ParticipationStatus.CLOSED, history[1].NewStatus);
            Assert.Equal(DateTimeKind.Utc, history[1].ChangedAtUtc.Kind);
        }

        [Fact]
        public async Task Patch_WithoutAuth_Returns401()
        {
            var id = await SeedAsync(ItineraryStatus.PUBLISHED);

            var resp = await Client.SendAsync(Participation(id, new { isOpen = true }, role: null));

            Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
            Assert.Equal(ParticipationStatus.CLOSED, (await LoadAsync(id)).ParticipationStatus);
        }

        [Fact]
        public async Task Patch_AsNonEditorRole_Returns403()
        {
            var id = await SeedAsync(ItineraryStatus.PUBLISHED);

            var resp = await Client.SendAsync(Participation(id, new { isOpen = true }, role: AppRoles.Viewer));

            Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
            var body = await resp.Content.ReadFromJsonAsync<ApiErrorResponse>();
            Assert.Equal("Forbidden", body?.Error);
            Assert.Equal(ParticipationStatus.CLOSED, (await LoadAsync(id)).ParticipationStatus);
            Assert.Empty(_observer.Received);
        }

        [Fact]
        public async Task Patch_AsDifferentEditor_Returns403()
        {
            var id = await SeedAsync(ItineraryStatus.PUBLISHED, editorId: 1);

            var resp = await Client.SendAsync(Participation(id, new { isOpen = true }, userId: 2));

            Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
            Assert.Equal(ParticipationStatus.CLOSED, (await LoadAsync(id)).ParticipationStatus);
            Assert.Empty(_observer.Received);
        }

        [Fact]
        public async Task Patch_NonExistentItinerary_Returns404()
        {
            var resp = await Client.SendAsync(Participation(99999, new { isOpen = true }));

            Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
            Assert.Empty(_observer.Received);
        }

        [Fact]
        public async Task Patch_DraftItinerary_Returns409AndStaysDraft()
        {
            var id = await SeedAsync(ItineraryStatus.DRAFT);

            var resp = await Client.SendAsync(Participation(id, new { isOpen = true }));

            Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
            var draft = await LoadAsync(id);
            Assert.Equal(ItineraryStatus.DRAFT, draft.Status);
            Assert.Equal(ParticipationStatus.CLOSED, draft.ParticipationStatus);
            Assert.Empty(_observer.Received);
        }

        [Fact]
        public async Task Patch_RedundantTransitions_Return409()
        {
            var id = await SeedAsync(ItineraryStatus.PUBLISHED);

            var closeClosed = await Client.SendAsync(Participation(id, new { isOpen = false }));
            Assert.Equal(HttpStatusCode.Conflict, closeClosed.StatusCode);

            Assert.Equal(HttpStatusCode.OK, (await Client.SendAsync(Participation(id, new { isOpen = true }))).StatusCode);

            var openOpen = await Client.SendAsync(Participation(id, new { isOpen = true }));
            Assert.Equal(HttpStatusCode.Conflict, openOpen.StatusCode);

            Assert.Single(_observer.Received); // the event is never emitted twice for the same open state
        }

        [Fact]
        public async Task Patch_MissingOrMalformedBody_Returns400()
        {
            var id = await SeedAsync(ItineraryStatus.PUBLISHED);

            var noBody = await Client.SendAsync(Participation(id, body: null));
            Assert.Equal(HttpStatusCode.BadRequest, noBody.StatusCode);

            var missingField = await Client.SendAsync(Participation(id, new { }));
            Assert.Equal(HttpStatusCode.BadRequest, missingField.StatusCode);

            var malformed = Participation(id, body: null);
            malformed.Content = new StringContent("{ \"isOpen\": \"maybe\" }", Encoding.UTF8, "application/json");
            Assert.Equal(HttpStatusCode.BadRequest, (await Client.SendAsync(malformed)).StatusCode);

            Assert.Equal(ParticipationStatus.CLOSED, (await LoadAsync(id)).ParticipationStatus);
        }
    }
}
