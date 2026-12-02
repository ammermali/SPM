using InteractiveItinerary.DTO;
using Microsoft.EntityFrameworkCore;

namespace InteractiveItinerary.Services
{
    public interface IItineraryService
    {
        /// <summary>
        /// Maps the incoming DTO to an <see cref="Entities.Itinerary"/>, forces its status to
        /// <see cref="Entities.ItineraryStatus.DRAFT"/>, and persists it with a system-assigned Id.
        /// </summary>
        Task<ItineraryDTO> CreateDraftAsync(CreateItineraryDTO dto, CancellationToken cancellationToken = default);

        Task<ItineraryDTO?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

        /// <summary>
        /// Verifies that the target itinerary exists and is in <see cref="Entities.ItineraryStatus.DRAFT"/> status,
        /// then associates an existing stop by its <paramref name="stopId"/>.
        /// </summary>
        Task<ItineraryDTO> AddStopAsync(int itineraryId, int stopId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Verifies that the target itinerary exists and is in <see cref="Entities.ItineraryStatus.DRAFT"/> status,
        /// validates the geolocated stop payload, creates the stop, and associates it with the itinerary.
        /// </summary>
        Task<StopDTO> AddStopAsync(int itineraryId, StopRequestDTO dto, CancellationToken cancellationToken = default);

        /// <summary>
        /// Verifies that the target itinerary exists, is in <see cref="Entities.ItineraryStatus.DRAFT"/> status,
        /// and contains <paramref name="stopId"/>, then updates the stop's data and coordinates.
        /// </summary>
        Task<StopDTO> UpdateStopAsync(int itineraryId, int stopId, StopRequestDTO dto, CancellationToken cancellationToken = default);

        /// <summary>Returns the ordered stops (with coordinates) for an itinerary, or <c>null</c> if not found or hidden.</summary>
        Task<IReadOnlyList<StopDTO>?> GetStopsAsync(int itineraryId, bool includeDrafts = true, CancellationToken cancellationToken = default);

        /// <summary>Returns a single stop belonging to <paramref name="itineraryId"/>, or <c>null</c> if not found or hidden.</summary>
        Task<StopDTO?> GetStopByIdAsync(int itineraryId, int stopId, bool includeDrafts = true, CancellationToken cancellationToken = default);

        /// <summary>Removes a stop association from a draft itinerary after validating that the itinerary exists, is still in draft status,
        /// and includes the target stop.</summary>
        Task RemoveStopAsync(int itineraryId, int stopId, CancellationToken cancellationToken = default);

        /// <summary> Verifies that the target itinerary exists and is in <see cref="Entities.ItineraryStatus.DRAFT"/> status,
        /// validates and persists the new stop sequence inside a transaction, and returns the updated stops in order.
        /// </summary>
        Task<IReadOnlyList<StopDTO>> ReorderStopsAsync(
            int itineraryId,
            IReadOnlyList<int> stopIds,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Validates publishing preconditions and transitions a DRAFT itinerary to PUBLISHED in a transaction.
        /// </summary>
        Task<ItineraryDTO> PublishAsync(int itineraryId, CancellationToken cancellationToken = default);
    }
}
