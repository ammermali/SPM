using InteractiveItinerary.DTO;

namespace InteractiveItinerary.Services
{
    public interface IExperienceService
    {
        /// <summary>
        /// Validates and persists a new <c>PENDING</c> experience proposal for an open published itinerary.
        /// </summary>
        Task<ExperienceDTO> ProposeAsync(
            int itineraryId,
            ProposeExperienceDTO dto,
            int operatorId,
            CancellationToken cancellationToken = default);
    }
}
