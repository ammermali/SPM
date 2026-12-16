using System.Security.Claims;
using InteractiveItinerary.DTO;
using InteractiveItinerary.Exceptions;
using InteractiveItinerary.Security;
using InteractiveItinerary.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InteractiveItinerary.Controllers
{
    [ApiController]
    [Route("api/itineraries")]
    public class ItinerariesController : ControllerBase
    {
        private readonly IItineraryService _itineraryService;

        public ItinerariesController(IItineraryService itineraryService)
        {
            _itineraryService = itineraryService;
        }

        [HttpGet("published")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(IReadOnlyList<ItineraryDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
        public async Task<ActionResult<IReadOnlyList<ItineraryDTO>>> GetPublished(
            [FromQuery] string? theme = null,
            [FromQuery] string? geographicArea = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            CancellationToken cancellationToken = default)
        {
            return await ExecuteServiceCallAsync(async () =>
            {
                var published = await _itineraryService.GetPublishedAsync(
                    theme, geographicArea, page, pageSize, cancellationToken);
                return Ok(published);
            });
        }

        [HttpGet("{id:int}")]
        [ProducesResponseType(typeof(ItineraryDTO), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ItineraryDTO>> GetById(int id, CancellationToken cancellationToken)
        {
            var itinerary = await _itineraryService.GetByIdAsync(
                id,
                includeDrafts: User.IsInRole(AppRoles.Editor),
                editorId: GetCurrentEditorId(),
                cancellationToken: cancellationToken);

            return itinerary is null ? ItineraryNotFound(id) : Ok(itinerary);
        }

        [HttpPost("create")]
        [Authorize(Policy = AuthorizationPolicies.CanCreateItinerary)]
        [ProducesResponseType(typeof(ItineraryDTO), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
        public async Task<ActionResult<ItineraryDTO>> Create(
            [FromBody] CreateItineraryDTO? dto,
            CancellationToken cancellationToken)
        {
            return await ExecuteEditorActionAsync(dto, "create an itinerary", async body =>
            {
                var created = await _itineraryService.CreateDraftAsync(body, GetCurrentEditorId(), cancellationToken);
                return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
            });
        }

        [HttpGet("{id:int}/stops")]
        [ProducesResponseType(typeof(IReadOnlyList<StopDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        public async Task<ActionResult<IReadOnlyList<StopDTO>>> GetStops(int id, CancellationToken cancellationToken)
        {
            var stops = await _itineraryService.GetStopsAsync(
                id,
                includeDrafts: User.IsInRole(AppRoles.Editor),
                editorId: GetCurrentEditorId(),
                cancellationToken: cancellationToken);

            return stops is null ? ItineraryNotFound(id) : Ok(stops);
        }

        [HttpGet("{id:int}/stops/{stopId:int}")]
        [ProducesResponseType(typeof(StopDTO), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        public async Task<ActionResult<StopDTO>> GetStopById(int id, int stopId, CancellationToken cancellationToken)
        {
            var stop = await _itineraryService.GetStopByIdAsync(
                id,
                stopId,
                includeDrafts: User.IsInRole(AppRoles.Editor),
                editorId: GetCurrentEditorId(),
                cancellationToken: cancellationToken);

            if (stop is null)
            {
                return NotFound(new ApiErrorResponse(
                    StatusCodes.Status404NotFound,
                    "NotFound",
                    $"Stop with id {stopId} was not found in itinerary {id}."));
            }

            return Ok(stop);
        }

        [HttpGet("{id:int}/segments")]
        [ProducesResponseType(typeof(IReadOnlyList<SegmentDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        public async Task<ActionResult<IReadOnlyList<SegmentDTO>>> GetSegments(int id, CancellationToken cancellationToken)
        {
            var segments = await _itineraryService.GetSegmentsAsync(
                id,
                includeDrafts: User.IsInRole(AppRoles.Editor),
                editorId: GetCurrentEditorId(),
                cancellationToken: cancellationToken);

            return segments is null ? ItineraryNotFound(id) : Ok(segments);
        }

        [HttpPost("{id:int}/stops")]
        [Authorize(Policy = AuthorizationPolicies.CanManageItineraries)]
        [ProducesResponseType(typeof(StopDTO), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
        public async Task<ActionResult<StopDTO>> AddStop(
            int id,
            [FromBody] StopRequestDTO? dto,
            CancellationToken cancellationToken)
        {
            return await ExecuteEditorActionAsync(dto, "modify an itinerary's stops", async body =>
            {
                var created = await _itineraryService.AddStopAsync(id, body, GetCurrentEditorId(), cancellationToken);
                return CreatedAtAction(nameof(GetStopById), new { id, stopId = created.Id }, created);
            });
        }

        [HttpPut("{id:int}/stops/{stopId:int}")]
        [Authorize(Policy = AuthorizationPolicies.CanManageItineraries)]
        [ProducesResponseType(typeof(StopDTO), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
        public async Task<ActionResult<StopDTO>> UpdateStop(
            int id,
            int stopId,
            [FromBody] StopRequestDTO? dto,
            CancellationToken cancellationToken)
        {
            return await ExecuteEditorActionAsync(dto, "modify an itinerary's stops", async body =>
            {
                var updated = await _itineraryService.UpdateStopAsync(id, stopId, body, GetCurrentEditorId(), cancellationToken);
                return Ok(updated);
            });
        }

        [HttpDelete("{id:int}/stops/{stopId:int}")]
        [Authorize(Policy = AuthorizationPolicies.CanManageItineraries)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
        public async Task<IActionResult> RemoveStop(int id, int stopId, CancellationToken cancellationToken)
        {
            return await ExecuteEditorCallAsync("remove a stop from an itinerary", async () =>
            {
                await _itineraryService.RemoveStopAsync(id, stopId, GetCurrentEditorId(), cancellationToken);
                return NoContent();
            });
        }

        [HttpPatch("{id:int}/stops/reorder")]
        [Authorize(Policy = AuthorizationPolicies.CanManageItineraries)]
        [ProducesResponseType(typeof(IReadOnlyList<StopDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
        public async Task<ActionResult<IReadOnlyList<StopDTO>>> ReorderStops(
            int id,
            [FromBody] ReorderStopsDTO? dto,
            CancellationToken cancellationToken)
        {
            return await ExecuteEditorActionAsync(dto, "reorder an itinerary's stops", async body =>
            {
                var reordered = await _itineraryService.ReorderStopsAsync(id, body.StopIds, GetCurrentEditorId(), cancellationToken);
                return Ok(reordered);
            });
        }

        [HttpPatch("{id:int}/publish")]
        [Authorize(Policy = AuthorizationPolicies.CanManageItineraries)]
        [ProducesResponseType(typeof(ItineraryDTO), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ItineraryDTO>> Publish(int id, CancellationToken cancellationToken)
        {
            return await ExecuteEditorCallAsync("publish an itinerary", async () =>
            {
                var published = await _itineraryService.PublishAsync(id, GetCurrentEditorId(), cancellationToken);
                return Ok(published);
            });
        }

        [HttpPatch("{id:int}/participation")]
        [Authorize(Policy = AuthorizationPolicies.CanManageItineraries)]
        [ProducesResponseType(typeof(ItineraryDTO), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ItineraryDTO>> SetParticipation(
            int id,
            [FromBody] SetParticipationDTO? dto,
            CancellationToken cancellationToken)
        {
            return await ExecuteEditorActionAsync(dto, "change an itinerary's participation status", async body =>
            {
                if (body.IsOpen is not { } isOpen)
                {
                    return BadRequest(new ApiErrorResponse(
                        StatusCodes.Status400BadRequest,
                        "ValidationError",
                        "The 'isOpen' field is required.",
                        new Dictionary<string, string[]> { ["isOpen"] = new[] { "The 'isOpen' field is required." } }));
                }

                var updated = await _itineraryService.SetParticipationAsync(id, isOpen, GetCurrentEditorId(), cancellationToken);
                return Ok(updated);
            });
        }

        private int GetCurrentEditorId()
        {
            var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(raw, out var id) && id > 0 ? id : 1;
        }

        private ActionResult ItineraryNotFound(int id)
            => NotFound(new ApiErrorResponse(StatusCodes.Status404NotFound, "NotFound", $"Itinerary with id {id} was not found."));

        private ActionResult? EnsureEditorRole(string actionDescription)
        {
            // Explicit check so direct controller calls (outside the auth middleware) also enforce the role.
            if (User.IsInRole(AppRoles.Editor))
                return null;

            return StatusCode(StatusCodes.Status403Forbidden, new ApiErrorResponse(
                StatusCodes.Status403Forbidden,
                "Forbidden",
                $"You do not have the required role ({AppRoles.Editor}) to {actionDescription}."));
        }

        private async Task<ActionResult> ExecuteEditorActionAsync<TBody>(
            TBody? body,
            string actionDescription,
            Func<TBody, Task<ActionResult>> action)
            where TBody : class
        {
            return await ExecuteEditorCallAsync(actionDescription, async () =>
            {
                if (body is null)
                {
                    return BadRequest(new ApiErrorResponse(
                        StatusCodes.Status400BadRequest,
                        "ValidationError",
                        "Request body is required."));
                }

                return await action(body);
            });
        }

        private async Task<ActionResult> ExecuteEditorCallAsync(string actionDescription, Func<Task<ActionResult>> action)
        {
            if (EnsureEditorRole(actionDescription) is { } forbidden)
                return forbidden;

            return await ExecuteServiceCallAsync(action);
        }

        private async Task<ActionResult> ExecuteServiceCallAsync(Func<Task<ActionResult>> action)
        {
            try
            {
                return await action();
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new ApiErrorResponse(
                    StatusCodes.Status403Forbidden,
                    "Forbidden",
                    ex.Message));
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new ApiErrorResponse(StatusCodes.Status404NotFound, "NotFound", ex.Message));
            }
            catch (ItineraryStateConflictException ex)
            {
                return Conflict(new ApiErrorResponse(StatusCodes.Status409Conflict, "Conflict", ex.Message));
            }
            catch (PublishValidationException ex)
            {
                return BadRequest(new ApiErrorResponse(
                    StatusCodes.Status400BadRequest,
                    "ValidationError",
                    ex.Message,
                    new Dictionary<string, string[]> { ["publish"] = ex.Errors.ToArray() }));
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                return BadRequest(new ApiErrorResponse(StatusCodes.Status400BadRequest, "ValidationError", ex.Message));
            }
        }
    }
}
