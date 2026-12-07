using System.Security.Claims;
using System.Text.Json;
using InteractiveItinerary.Controllers;
using InteractiveItinerary.DTO;
using InteractiveItinerary.Entities;
using InteractiveItinerary.Repositories;
using InteractiveItinerary.Security;
using InteractiveItinerary.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace InteractiveItinerary.Tests
{
    public class ItinerariesControllerTests
    {
        private static ItinerariesController CreateController(TestSqliteDb db, params string[] roles)
        {
            var service = new ItineraryService(new ItineraryRepository(db.CreateContext()));
            var controller = new ItinerariesController(service);

            var claims = roles.Select(r => new Claim(ClaimTypes.Role, r)).ToList();
            var identity = claims.Count > 0
                ? new ClaimsIdentity(claims, HeaderRoleAuthHandler.SchemeName)
                : new ClaimsIdentity();

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(identity)
                }
            };

            return controller;
        }

        [Fact]
        public async Task Create_WithEditorRole_Returns201CreatedWithRouteAndDraftBody()
        {
            using var db = new TestSqliteDb();
            var controller = CreateController(db, AppRoles.Editor);

            var input = new CreateItineraryDTO
            {
                Title = "Medieval Florence",
                Theme = "History",
                Description = "Towers and bridges.",
                GeographicArea = "Florence"
            };

            var actionResult = await controller.Create(input, CancellationToken.None);

            var created = Assert.IsType<CreatedAtActionResult>(actionResult.Result);
            Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
            Assert.Equal(nameof(ItinerariesController.GetById), created.ActionName);

            var body = Assert.IsType<ItineraryDTO>(created.Value);
            Assert.True(body.Id > 0);
            Assert.Equal(body.Id, created.RouteValues?["id"]);
            Assert.Equal(ItineraryStatus.DRAFT, body.Status);
            Assert.Equal("Medieval Florence", body.Title);
        }

        [Fact]
        public async Task Create_WithUnauthorizedRole_Returns403ForbiddenWithStructuredError()
        {
            using var db = new TestSqliteDb();
            var controller = CreateController(db, AppRoles.Viewer);

            var input = TestSqliteDb.MakeCreateDto("Blocked Draft");
            var actionResult = await controller.Create(input, CancellationToken.None);

            var objectResult = Assert.IsType<ObjectResult>(actionResult.Result);
            Assert.Equal(StatusCodes.Status403Forbidden, objectResult.StatusCode);

            var error = Assert.IsType<ApiErrorResponse>(objectResult.Value);
            Assert.Equal(StatusCodes.Status403Forbidden, error.Status);
            Assert.Equal("Forbidden", error.Error);

            using var verifyCtx = db.CreateContext();
            Assert.Empty(verifyCtx.Itineraries);
        }

        [Fact]
        public async Task Create_WithNullBody_Returns400BadRequestWithStructuredError()
        {
            using var db = new TestSqliteDb();
            var controller = CreateController(db, AppRoles.Editor);

            var actionResult = await controller.Create(null, CancellationToken.None);

            var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult.Result);
            Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);

            var error = Assert.IsType<ApiErrorResponse>(badRequest.Value);
            Assert.Equal(StatusCodes.Status400BadRequest, error.Status);
            Assert.Equal("ValidationError", error.Error);
        }

        [Fact]
        public async Task GetById_ReturnsOkWhenFoundAndNotFoundWhenMissing()
        {
            using var db = new TestSqliteDb();
            var controller = CreateController(db, AppRoles.Editor);

            var createResult = await controller.Create(TestSqliteDb.MakeCreateDto("Saved"), CancellationToken.None);
            var created = Assert.IsType<ItineraryDTO>(Assert.IsType<CreatedAtActionResult>(createResult.Result).Value);

            var okResult = await controller.GetById(created.Id, CancellationToken.None);
            var ok = Assert.IsType<OkObjectResult>(okResult.Result);
            var fetched = Assert.IsType<ItineraryDTO>(ok.Value);
            Assert.Equal(created.Id, fetched.Id);

            var missingResult = await controller.GetById(99999, CancellationToken.None);
            var notFound = Assert.IsType<NotFoundObjectResult>(missingResult.Result);
            var error = Assert.IsType<ApiErrorResponse>(notFound.Value);
            Assert.Equal(StatusCodes.Status404NotFound, error.Status);
        }

        [Fact]
        public async Task AuthorizationMiddlewareResultHandler_Forbidden_Writes403ApiErrorResponse()
        {
            var handler = new ApiAuthorizationMiddlewareResultHandler();
            var httpContext = new DefaultHttpContext();
            httpContext.Response.Body = new MemoryStream();

            var policy = new AuthorizationPolicyBuilder().RequireRole(AppRoles.Editor).Build();

            await handler.HandleAsync(
                _ => Task.CompletedTask,
                httpContext,
                policy,
                PolicyAuthorizationResult.Forbid());

            Assert.Equal(StatusCodes.Status403Forbidden, httpContext.Response.StatusCode);
            httpContext.Response.Body.Position = 0;
            var error = await JsonSerializer.DeserializeAsync<ApiErrorResponse>(
                httpContext.Response.Body,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            Assert.NotNull(error);
            Assert.Equal(StatusCodes.Status403Forbidden, error.Status);
            Assert.Equal("Forbidden", error.Error);
        }

        [Fact]
        public async Task AddAndUpdateStop_WithUnauthorizedRole_Returns403AndDoesNotModify_AC05()
        {
            using var db = new TestSqliteDb();
            var editor = CreateController(db, AppRoles.Editor);
            var created = Assert.IsType<ItineraryDTO>(
                Assert.IsType<CreatedAtActionResult>((await editor.Create(TestSqliteDb.MakeCreateDto("Draft"), CancellationToken.None)).Result).Value);

            var stopResult = await editor.AddStop(created.Id, new StopRequestDTO
            {
                Name = "Initial",
                Description = "Desc",
                Latitude = 41.9,
                Longitude = 12.5,
                Address = "Addr"
            }, CancellationToken.None);
            var addedStop = Assert.IsType<StopDTO>(Assert.IsType<CreatedAtActionResult>(stopResult.Result).Value);

            var viewer = CreateController(db, AppRoles.Viewer);
            var payload = new StopRequestDTO { Name = "Tampered", Description = "d", Latitude = 0, Longitude = 0, Address = "a" };

            var addForbidden = Assert.IsType<ObjectResult>((await viewer.AddStop(created.Id, payload, CancellationToken.None)).Result);
            Assert.Equal(StatusCodes.Status403Forbidden, addForbidden.StatusCode);
            Assert.Equal("Forbidden", Assert.IsType<ApiErrorResponse>(addForbidden.Value).Error);

            var updateForbidden = Assert.IsType<ObjectResult>((await viewer.UpdateStop(created.Id, addedStop.Id, payload, CancellationToken.None)).Result);
            Assert.Equal(StatusCodes.Status403Forbidden, updateForbidden.StatusCode);
            Assert.Equal("Forbidden", Assert.IsType<ApiErrorResponse>(updateForbidden.Value).Error);

            var stopsResult = Assert.IsType<OkObjectResult>((await editor.GetStops(created.Id, CancellationToken.None)).Result);
            var stops = Assert.IsAssignableFrom<IReadOnlyList<StopDTO>>(stopsResult.Value);
            Assert.Single(stops);
            Assert.Equal("Initial", stops[0].Name);
        }

        [Fact]
        public async Task AddStop_OutOfRangeCoordinates_Returns400BadRequest_AC04()
        {
            using var db = new TestSqliteDb();
            var editor = CreateController(db, AppRoles.Editor);
            var created = Assert.IsType<ItineraryDTO>(
                Assert.IsType<CreatedAtActionResult>((await editor.Create(TestSqliteDb.MakeCreateDto("Draft"), CancellationToken.None)).Result).Value);

            var bad = new StopRequestDTO { Name = "Bad", Description = "d", Latitude = 91, Longitude = 0, Address = "Addr" };
            var badResult = Assert.IsType<BadRequestObjectResult>((await editor.AddStop(created.Id, bad, CancellationToken.None)).Result);
            var error = Assert.IsType<ApiErrorResponse>(badResult.Value);
            Assert.Equal(StatusCodes.Status400BadRequest, error.Status);
            Assert.Equal("ValidationError", error.Error);
        }

        [Fact]
        public async Task GetByIdAndGetStops_HidesDraftFromNonEditorButShowsPublished()
        {
            using var db = new TestSqliteDb();
            int draftId, publishedId;

            using (var ctx = db.CreateContext())
            {
                var repo = new ItineraryRepository(ctx);
                draftId = (await repo.AddAsync(new Itinerary
                {
                    Title = "Secret Draft",
                    Status = ItineraryStatus.DRAFT,
                    Stops = { TestSqliteDb.MakeStop("Hidden Stop") }
                })).Id;
                publishedId = (await repo.AddAsync(new Itinerary
                {
                    Title = "Public Route",
                    Status = ItineraryStatus.PUBLISHED,
                    Stops = { TestSqliteDb.MakeStop("Public Stop") }
                })).Id;
            }

            var viewer = CreateController(db, AppRoles.Viewer);
            Assert.IsType<NotFoundObjectResult>((await viewer.GetById(draftId, CancellationToken.None)).Result);
            Assert.IsType<NotFoundObjectResult>((await viewer.GetStops(draftId, CancellationToken.None)).Result);

            var pubGet = Assert.IsType<OkObjectResult>((await viewer.GetById(publishedId, CancellationToken.None)).Result);
            Assert.Equal("Public Route", Assert.IsType<ItineraryDTO>(pubGet.Value).Title);
            var pubStops = Assert.IsType<OkObjectResult>((await viewer.GetStops(publishedId, CancellationToken.None)).Result);
            Assert.Single(Assert.IsAssignableFrom<IReadOnlyList<StopDTO>>(pubStops.Value));

            var editor = CreateController(db, AppRoles.Editor);
            Assert.IsType<OkObjectResult>((await editor.GetById(draftId, CancellationToken.None)).Result);
            Assert.IsType<OkObjectResult>((await editor.GetStops(draftId, CancellationToken.None)).Result);
        }

        [Fact]
        public async Task AddStop_Returns201ForDraft_404ForMissing_409ForPublished()
        {
            using var db = new TestSqliteDb();
            int draftId, publishedId;

            using (var ctx = db.CreateContext())
            {
                var repo = new ItineraryRepository(ctx);
                draftId = (await repo.AddAsync(new Itinerary { Title = "Draft", Status = ItineraryStatus.DRAFT })).Id;
                publishedId = (await repo.AddAsync(new Itinerary { Title = "Published", Status = ItineraryStatus.PUBLISHED })).Id;
            }

            var editor = CreateController(db, AppRoles.Editor);
            var payload = new StopRequestDTO
            {
                Name = "Piazza Navona",
                Description = "Fountain square",
                Latitude = 41.8992,
                Longitude = 12.4731,
                Address = "Piazza Navona"
            };

            var created = Assert.IsType<CreatedAtActionResult>((await editor.AddStop(draftId, payload, CancellationToken.None)).Result);
            Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
            Assert.Equal(nameof(ItinerariesController.GetStopById), created.ActionName);
            var stop = Assert.IsType<StopDTO>(created.Value);
            Assert.Equal(stop.Id, created.RouteValues?["stopId"]);
            Assert.Equal("Piazza Navona", stop.Name);

            var notFound = Assert.IsType<NotFoundObjectResult>((await editor.AddStop(99999, payload, CancellationToken.None)).Result);
            Assert.Equal(StatusCodes.Status404NotFound, Assert.IsType<ApiErrorResponse>(notFound.Value).Status);

            var conflict = Assert.IsType<ConflictObjectResult>((await editor.AddStop(publishedId, payload, CancellationToken.None)).Result);
            Assert.Equal(StatusCodes.Status409Conflict, Assert.IsType<ApiErrorResponse>(conflict.Value).Status);
        }

        [Fact]
        public async Task UpdateStop_Returns200ForDraft_400ForBadCoords_404ForMissing_409ForPublished()
        {
            using var db = new TestSqliteDb();
            int draftId, publishedId, draftStopId, publishedStopId;

            using (var ctx = db.CreateContext())
            {
                var repo = new ItineraryRepository(ctx);
                var draft = await repo.AddAsync(new Itinerary
                {
                    Title = "Draft",
                    Status = ItineraryStatus.DRAFT,
                    Stops = { TestSqliteDb.MakeStop("Original") }
                });
                var published = await repo.AddAsync(new Itinerary
                {
                    Title = "Published",
                    Status = ItineraryStatus.PUBLISHED,
                    Stops = { TestSqliteDb.MakeStop("Locked") }
                });
                draftId = draft.Id;
                draftStopId = draft.Stops[0].Id;
                publishedId = published.Id;
                publishedStopId = published.Stops[0].Id;
            }

            var editor = CreateController(db, AppRoles.Editor);
            var validUpdate = new StopRequestDTO
            {
                Name = "Updated",
                Description = "Updated desc",
                Latitude = 41.9028,
                Longitude = 12.4964,
                Address = "New Addr"
            };

            var ok = Assert.IsType<OkObjectResult>((await editor.UpdateStop(draftId, draftStopId, validUpdate, CancellationToken.None)).Result);
            Assert.Equal("Updated", Assert.IsType<StopDTO>(ok.Value).Name);

            var badCoords = new StopRequestDTO { Name = "Bad", Description = "d", Latitude = -95, Longitude = 0, Address = "Addr" };
            var bad = Assert.IsType<BadRequestObjectResult>((await editor.UpdateStop(draftId, draftStopId, badCoords, CancellationToken.None)).Result);
            Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ApiErrorResponse>(bad.Value).Status);

            var missingItinerary = Assert.IsType<NotFoundObjectResult>((await editor.UpdateStop(99999, draftStopId, validUpdate, CancellationToken.None)).Result);
            Assert.Equal(StatusCodes.Status404NotFound, Assert.IsType<ApiErrorResponse>(missingItinerary.Value).Status);

            var missingStop = Assert.IsType<NotFoundObjectResult>((await editor.UpdateStop(draftId, 99999, validUpdate, CancellationToken.None)).Result);
            Assert.Equal(StatusCodes.Status404NotFound, Assert.IsType<ApiErrorResponse>(missingStop.Value).Status);

            var conflict = Assert.IsType<ConflictObjectResult>((await editor.UpdateStop(publishedId, publishedStopId, validUpdate, CancellationToken.None)).Result);
            Assert.Equal(StatusCodes.Status409Conflict, Assert.IsType<ApiErrorResponse>(conflict.Value).Status);
        }

        [Fact]
        public async Task GetStopById_Returns200WhenFound_And404WhenMissingOrHiddenDraft()
        {
            using var db = new TestSqliteDb();
            int draftId, publishedId, draftStopId, publishedStopId;

            using (var ctx = db.CreateContext())
            {
                var repo = new ItineraryRepository(ctx);
                var draft = await repo.AddAsync(new Itinerary
                {
                    Title = "Draft",
                    Status = ItineraryStatus.DRAFT,
                    Stops = { TestSqliteDb.MakeStop("Draft Stop") }
                });
                var published = await repo.AddAsync(new Itinerary
                {
                    Title = "Published",
                    Status = ItineraryStatus.PUBLISHED,
                    Stops = { TestSqliteDb.MakeStop("Published Stop") }
                });
                draftId = draft.Id;
                draftStopId = draft.Stops[0].Id;
                publishedId = published.Id;
                publishedStopId = published.Stops[0].Id;
            }

            var viewer = CreateController(db, AppRoles.Viewer);
            Assert.IsType<NotFoundObjectResult>((await viewer.GetStopById(draftId, draftStopId, CancellationToken.None)).Result);
            Assert.IsType<NotFoundObjectResult>((await viewer.GetStopById(publishedId, draftStopId, CancellationToken.None)).Result);

            var pubOk = Assert.IsType<OkObjectResult>((await viewer.GetStopById(publishedId, publishedStopId, CancellationToken.None)).Result);
            Assert.Equal("Published Stop", Assert.IsType<StopDTO>(pubOk.Value).Name);

            var editor = CreateController(db, AppRoles.Editor);
            var draftOk = Assert.IsType<OkObjectResult>((await editor.GetStopById(draftId, draftStopId, CancellationToken.None)).Result);
            Assert.Equal("Draft Stop", Assert.IsType<StopDTO>(draftOk.Value).Name);
        }

        [Fact]
        public async Task Publish_ValidDraft_Returns200_PreservesStopOrder_AndRejectsRepublishWith409()
        {
            using var db = new TestSqliteDb();
            int draftId, s1Id, s2Id;

            using (var ctx = db.CreateContext())
            {
                var repo = new ItineraryRepository(ctx);
                var draft = await repo.AddAsync(new Itinerary
                {
                    Title = "Rome Walk",
                    Theme = "History",
                    Description = "Historic walk",
                    Status = ItineraryStatus.DRAFT,
                    Stops = { TestSqliteDb.MakeStop("First", 41.91, 12.51), TestSqliteDb.MakeStop("Second", 41.92, 12.52) }
                });
                draftId = draft.Id;
                s1Id = draft.Stops[0].Id;
                s2Id = draft.Stops[1].Id;
            }

            var editor = CreateController(db, AppRoles.Editor);

            var ok = Assert.IsType<OkObjectResult>((await editor.Publish(draftId, CancellationToken.None)).Result);
            var dto = Assert.IsType<ItineraryDTO>(ok.Value);
            Assert.Equal(ItineraryStatus.PUBLISHED, dto.Status);
            Assert.NotNull(dto.PublishedAt);
            Assert.Equal(new[] { s1Id, s2Id }, dto.Stops);

            var conflict = Assert.IsType<ConflictObjectResult>((await editor.Publish(draftId, CancellationToken.None)).Result);
            Assert.Equal(StatusCodes.Status409Conflict, Assert.IsType<ApiErrorResponse>(conflict.Value).Status);
        }

        [Fact]
        public async Task Publish_IncompleteDraft_Missing_AndUnauthorized_Return400_404_403()
        {
            using var db = new TestSqliteDb();
            int emptyDraftId;

            using (var ctx = db.CreateContext())
            {
                var repo = new ItineraryRepository(ctx);
                emptyDraftId = (await repo.AddAsync(new Itinerary { Title = "Empty Draft", Theme = "Art" })).Id;
            }

            var editor = CreateController(db, AppRoles.Editor);
            var bad = Assert.IsType<BadRequestObjectResult>((await editor.Publish(emptyDraftId, CancellationToken.None)).Result);
            Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ApiErrorResponse>(bad.Value).Status);

            var notFound = Assert.IsType<NotFoundObjectResult>((await editor.Publish(99999, CancellationToken.None)).Result);
            Assert.Equal(StatusCodes.Status404NotFound, Assert.IsType<ApiErrorResponse>(notFound.Value).Status);

            var viewer = CreateController(db, AppRoles.Viewer);
            var forbidden = Assert.IsType<ObjectResult>((await viewer.Publish(emptyDraftId, CancellationToken.None)).Result);
            Assert.Equal(StatusCodes.Status403Forbidden, forbidden.StatusCode);
            Assert.Equal("Forbidden", Assert.IsType<ApiErrorResponse>(forbidden.Value).Error);
        }

        [Fact]
        public async Task RemoveAndReorderStops_OnPublishedItinerary_Return409Conflict()
        {
            using var db = new TestSqliteDb();
            int publishedId, s1Id, s2Id;

            using (var ctx = db.CreateContext())
            {
                var repo = new ItineraryRepository(ctx);
                var published = await repo.AddAsync(new Itinerary
                {
                    Title = "Published",
                    Theme = "Art",
                    Status = ItineraryStatus.PUBLISHED,
                    Stops = { TestSqliteDb.MakeStop("S1", 41.91, 12.51), TestSqliteDb.MakeStop("S2", 41.92, 12.52) }
                });
                publishedId = published.Id;
                s1Id = published.Stops[0].Id;
                s2Id = published.Stops[1].Id;
            }

            var editor = CreateController(db, AppRoles.Editor);

            var removeConflict = Assert.IsType<ConflictObjectResult>(
                await editor.RemoveStop(publishedId, s1Id, CancellationToken.None));
            Assert.Equal(StatusCodes.Status409Conflict, Assert.IsType<ApiErrorResponse>(removeConflict.Value).Status);

            var reorderConflict = Assert.IsType<ConflictObjectResult>(
                (await editor.ReorderStops(publishedId, new ReorderStopsDTO { StopIds = new List<int> { s2Id, s1Id } }, CancellationToken.None)).Result);
            Assert.Equal(StatusCodes.Status409Conflict, Assert.IsType<ApiErrorResponse>(reorderConflict.Value).Status);
        }

        [Fact]
        public async Task GetById_PublicCaller_ReturnsPublishedItineraryWithOrderedStops()
        {
            using var db = new TestSqliteDb();
            var editor = CreateController(db, AppRoles.Editor);

            var created = Assert.IsType<ItineraryDTO>(
                Assert.IsType<CreatedAtActionResult>(
                    (await editor.Create(new CreateItineraryDTO { Title = "Rome", Theme = "Art", Description = "Desc", GeographicArea = "Italy" }, CancellationToken.None)).Result).Value);

            var s1 = Assert.IsType<StopDTO>(Assert.IsType<CreatedAtActionResult>(
                (await editor.AddStop(created.Id, new StopRequestDTO { Name = "S1", Description = "d", Latitude = 41.91, Longitude = 12.51, Address = "A1" }, CancellationToken.None)).Result).Value);
            var s2 = Assert.IsType<StopDTO>(Assert.IsType<CreatedAtActionResult>(
                (await editor.AddStop(created.Id, new StopRequestDTO { Name = "S2", Description = "d", Latitude = 41.92, Longitude = 12.52, Address = "A2" }, CancellationToken.None)).Result).Value);
            var s3 = Assert.IsType<StopDTO>(Assert.IsType<CreatedAtActionResult>(
                (await editor.AddStop(created.Id, new StopRequestDTO { Name = "S3", Description = "d", Latitude = 41.93, Longitude = 12.53, Address = "A3" }, CancellationToken.None)).Result).Value);

            await editor.ReorderStops(created.Id, new ReorderStopsDTO { StopIds = new List<int> { s3.Id, s1.Id, s2.Id } }, CancellationToken.None);
            await editor.Publish(created.Id, CancellationToken.None);

            var viewer = CreateController(db, AppRoles.Viewer);
            var ok = Assert.IsType<OkObjectResult>((await viewer.GetById(created.Id, CancellationToken.None)).Result);
            var published = Assert.IsType<ItineraryDTO>(ok.Value);
            Assert.Equal(ItineraryStatus.PUBLISHED, published.Status);
            Assert.Equal(new[] { s3.Id, s1.Id, s2.Id }, published.Stops);

            var stopsOk = Assert.IsType<OkObjectResult>((await viewer.GetStops(created.Id, CancellationToken.None)).Result);
            var stops = Assert.IsAssignableFrom<IReadOnlyList<StopDTO>>(stopsOk.Value);
            Assert.Equal(new[] { "S3", "S1", "S2" }, stops.Select(s => s.Name));
        }

        [Fact]
        public async Task Create_EmptyOrIncompleteDto_Returns400AndDoesNotSave_US01()
        {
            using var db = new TestSqliteDb();
            var editor = CreateController(db, AppRoles.Editor);

            var badResult = Assert.IsType<BadRequestObjectResult>(
                (await editor.Create(new CreateItineraryDTO { Title = "Only Title" }, CancellationToken.None)).Result);
            Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<ApiErrorResponse>(badResult.Value).Status);

            using var ctx = db.CreateContext();
            Assert.Empty(ctx.Itineraries);
        }

        [Fact]
        public async Task Publish_MultipleShortcomings_ReturnsAllErrorsIn400_US04()
        {
            using var db = new TestSqliteDb();
            int badId;

            using (var ctx = db.CreateContext())
            {
                var repo = new ItineraryRepository(ctx);
                badId = (await repo.AddAsync(new Itinerary { Title = " ", Theme = "", Description = "   " })).Id;
            }

            var editor = CreateController(db, AppRoles.Editor);
            var bad = Assert.IsType<BadRequestObjectResult>((await editor.Publish(badId, CancellationToken.None)).Result);
            var error = Assert.IsType<ApiErrorResponse>(bad.Value);
            Assert.NotNull(error.Errors);
            Assert.Equal(4, error.Errors!["publish"].Length);
        }
    }
}
