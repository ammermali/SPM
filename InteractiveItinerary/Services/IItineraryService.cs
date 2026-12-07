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
    }
}
