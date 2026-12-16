using InteractiveItinerary.Data;
using InteractiveItinerary.Entities;
using Microsoft.EntityFrameworkCore;

namespace InteractiveItinerary.Repositories
{
    public class ExperienceRepository : IExperienceRepository
    {
        private readonly ItineraryDbContext _context;

        public ExperienceRepository(ItineraryDbContext context)
        {
            _context = context;
        }

        public async Task<Experience> AddAsync(Experience experience, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(experience);

            _context.Experiences.Add(experience);
            await _context.SaveChangesAsync(cancellationToken);
            return experience;
        }

        public Task<Experience?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => _context.Experiences
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

        public async Task<IReadOnlyList<Experience>> GetByItineraryIdAsync(int itineraryId, CancellationToken cancellationToken = default)
            => await _context.Experiences
                .AsNoTracking()
                .Where(e => e.ItineraryId == itineraryId)
                .OrderBy(e => e.Id)
                .ToListAsync(cancellationToken);
    }
}
