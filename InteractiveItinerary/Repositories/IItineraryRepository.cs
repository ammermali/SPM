using InteractiveItinerary.Entities;

namespace InteractiveItinerary.Repositories
{
    /// <summary>
    /// Data access for <see cref="Itinerary"/> aggregates (itinerary + its ordered stops).
    /// </summary>
    public interface IItineraryRepository
    {
        /// <summary>Returns the itinerary with its stops (ordered), or <c>null</c> if not found. The result is tracked.</summary>
        Task<Itinerary?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

        /// <summary>Returns all itineraries with their ordered stops (read-only, not tracked).</summary>
        Task<IReadOnlyList<Itinerary>> GetAllAsync(CancellationToken cancellationToken = default);

        /// <summary>Returns the itineraries with the given status, with their ordered stops (read-only, not tracked).</summary>
        Task<IReadOnlyList<Itinerary>> GetByStatusAsync(ItineraryStatus status, CancellationToken cancellationToken = default);

        /// <summary>
        /// Returns a paginated list of PUBLISHED itineraries, optionally filtered by <paramref name="theme"/>
        /// and/or <paramref name="geographicArea"/> (read-only, ordered by Id, with ordered stops and segments).
        /// </summary>
        Task<IReadOnlyList<Itinerary>> GetPublishedAsync(
            string? theme = null,
            string? geographicArea = null,
            int page = 1,
            int pageSize = 20,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Persists a new itinerary. Stops with <c>Id == 0</c> are created; stops with an existing
        /// <c>Id</c> are linked (shared) without being duplicated. Returns the entity with its generated Id.
        /// </summary>
        Task<Itinerary> AddAsync(Itinerary itinerary, CancellationToken cancellationToken = default);

        /// <summary>
        /// Updates an existing itinerary and replaces its stop list (order included).
        /// Returns <c>false</c> if the itinerary does not exist.
        /// </summary>
        Task<bool> UpdateAsync(Itinerary itinerary, CancellationToken cancellationToken = default);

        /// <summary>
        /// Persists only the participation status of an existing itinerary (allowed on PUBLISHED itineraries,
        /// which are otherwise immutable) and optionally appends a <see cref="ParticipationHistory"/> audit record.
        /// Returns <c>false</c> if the itinerary does not exist.
        /// </summary>
        Task<bool> UpdateParticipationStatusAsync(
            Itinerary itinerary,
            ParticipationHistory? historyEntry = null,
            CancellationToken cancellationToken = default);

        /// <summary>Returns the chronological participation status change history for <paramref name="itineraryId"/>.</summary>
        Task<IReadOnlyList<ParticipationHistory>> GetParticipationHistoryAsync(
            int itineraryId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Deletes the itinerary and its stop links (shared stops are kept).
        /// Returns <c>false</c> if the itinerary does not exist.
        /// </summary>
        Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);

        Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default);

        /// <summary>Returns the stops associated with an itinerary in route <c>Position</c> order (read-only).</summary>
        Task<IReadOnlyList<Stop>> GetStopsByItineraryIdAsync(int itineraryId, CancellationToken cancellationToken = default);

        /// <summary>Returns a single stop by its <paramref name="stopId"/>, or <c>null</c> if not found (read-only).</summary>
        Task<Stop?> GetStopByIdAsync(int stopId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Updates a stop for DRAFT itineraries. If any PUBLISHED itinerary also references this stop,
        /// keeps the original stop unchanged for PUBLISHED itineraries and clones an updated stop for DRAFT itineraries.
        /// Returns <c>null</c> if the stop is not found.
        /// </summary>
        Task<Stop?> UpdateStopAsync(Stop stop, CancellationToken cancellationToken = default);

        /// <summary>Defines the repository contract to unlink a specific stop from an itinerary and shift subsequent stop positions down by one. </summary>
        Task<bool> RemoveStopAssociationAsync(int itineraryId, int stopId, CancellationToken cancellationToken = default);

        /// <summary>Executes <paramref name="action"/> inside a database transaction when supported by the provider.</summary>
        Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default);

        /// <summary>Replaces all calculated route segments for <paramref name="itineraryId"/>.</summary>
        Task ReplaceSegmentsAsync(int itineraryId, IReadOnlyList<Segment> segments, CancellationToken cancellationToken = default);
    }
}
