using InteractiveItinerary.Entities;

namespace InteractiveItinerary.Repositories
{
    /// <summary>
    /// Data access for <see cref="Experience"/> proposals.
    /// </summary>
    public interface IExperienceRepository
    {
        Task<Experience> AddAsync(Experience experience, CancellationToken cancellationToken = default);

        Task<Experience?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<Experience>> GetByItineraryIdAsync(int itineraryId, CancellationToken cancellationToken = default);
    }
}
