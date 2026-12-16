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
    [Route("api/itineraries/{id:int}/experiences")]
    public class ExperiencesController : ControllerBase
    {
        private readonly IExperienceService _experienceService;

        public ExperiencesController(IExperienceService experienceService)
        {
            _experienceService = experienceService;
        }

        [HttpPost]
        [Authorize(Policy = AuthorizationPolicies.CanProposeExperience)]
        [ProducesResponseType(typeof(ExperienceDTO), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status403Forbidden)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ExperienceDTO>> Propose(
            int id,
            [FromBody] ProposeExperienceDTO? dto,
            CancellationToken cancellationToken)
        {
            if (!User.IsInRole(AppRoles.Operator))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new ApiErrorResponse(
                    StatusCodes.Status403Forbidden,
                    "Forbidden",
                    $"You do not have the required role ({AppRoles.Operator}) to propose an experience."));
            }

            if (dto is null)
            {
                return BadRequest(new ApiErrorResponse(
                    StatusCodes.Status400BadRequest,
                    "ValidationError",
                    "Request body is required."));
            }

            try
            {
                var created = await _experienceService.ProposeAsync(id, dto, GetCurrentOperatorId(), cancellationToken);
                return Created($"/api/itineraries/{id}/experiences/{created.Id}", created);
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new ApiErrorResponse(
                    StatusCodes.Status403Forbidden, "Forbidden", ex.Message));
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new ApiErrorResponse(
                    StatusCodes.Status404NotFound, "NotFound", ex.Message));
            }
            catch (ItineraryStateConflictException ex)
            {
                return Conflict(new ApiErrorResponse(
                    StatusCodes.Status409Conflict, "Conflict", ex.Message));
            }
            catch (ExperienceValidationException ex)
            {
                return BadRequest(new ApiErrorResponse(
                    StatusCodes.Status400BadRequest,
                    "ValidationError",
                    ex.Message,
                    new Dictionary<string, string[]> { ["experience"] = ex.Errors.ToArray() }));
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                return BadRequest(new ApiErrorResponse(
                    StatusCodes.Status400BadRequest, "ValidationError", ex.Message));
            }
        }

        private int GetCurrentOperatorId()
        {
            var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(raw, out var id) && id > 0 ? id : 1;
        }
    }
}
