using InteractiveItinerary.DTO;

namespace InteractiveItinerary.Services
{
    public interface IItineraryService
    {
        /// <summary>
        /// Validates the DTO, assigns the owning <paramref name="editorId"/>, forces <see cref="Entities.ItineraryStatus.DRAFT"/>,
        /// and persists the itinerary with a system-assigned Id.
        /// </summary>
        Task<ItineraryDTO> CreateDraftAsync(CreateItineraryDTO dto, int editorId = 1, CancellationToken cancellationToken = default);

        Task<ItineraryDTO?> GetByIdAsync(int id, bool includeDrafts = true, int editorId = 1, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<ItineraryDTO>> GetPublishedAsync(
            string? theme = null,
            string? geographicArea = null,
            int page = 1,
            int pageSize = 20,
            CancellationToken cancellationToken = default);

        Task<ItineraryDTO> AddStopAsync(int itineraryId, int stopId, int editorId = 1, CancellationToken cancellationToken = default);

        Task<StopDTO> AddStopAsync(int itineraryId, StopRequestDTO dto, int editorId = 1, CancellationToken cancellationToken = default);

        Task<StopDTO> UpdateStopAsync(int itineraryId, int stopId, StopRequestDTO dto, int editorId = 1, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<StopDTO>?> GetStopsAsync(int itineraryId, bool includeDrafts = true, int editorId = 1, CancellationToken cancellationToken = default);

        Task<StopDTO?> GetStopByIdAsync(int itineraryId, int stopId, bool includeDrafts = true, int editorId = 1, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<SegmentDTO>?> GetSegmentsAsync(int itineraryId, bool includeDrafts = true, int editorId = 1, CancellationToken cancellationToken = default);

        Task RemoveStopAsync(int itineraryId, int stopId, int editorId = 1, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<StopDTO>> ReorderStopsAsync(
            int itineraryId,
            IReadOnlyList<int> stopIds,
            int editorId = 1,
            CancellationToken cancellationToken = default);

        Task<ItineraryDTO> PublishAsync(int itineraryId, int editorId = 1, CancellationToken cancellationToken = default);

        /// <summary>
        /// Opens (<paramref name="isOpen"/> = true) or closes participation on a PUBLISHED itinerary owned by <paramref name="editorId"/>.
        /// Never changes the itinerary lifecycle status. Observers are notified of
        /// <see cref="Events.ItineraryOpenedForParticipation"/> after a successful CLOSED → OPEN transition.
        /// </summary>
        /// <exception cref="KeyNotFoundException">The itinerary does not exist.</exception>
        /// <exception cref="UnauthorizedAccessException">The editor does not own the itinerary.</exception>
        /// <exception cref="Exceptions.ItineraryStateConflictException">The itinerary is a DRAFT or already in the requested state.</exception>
        Task<ItineraryDTO> SetParticipationAsync(int itineraryId, bool isOpen, int editorId = 1, CancellationToken cancellationToken = default);
    }
}
