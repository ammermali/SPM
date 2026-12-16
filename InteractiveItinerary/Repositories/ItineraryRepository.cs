using InteractiveItinerary.Data;
using InteractiveItinerary.Entities;
using Microsoft.EntityFrameworkCore;

namespace InteractiveItinerary.Repositories
{
    public class ItineraryRepository : IItineraryRepository
    {
        private readonly ItineraryDbContext _context;

        public ItineraryRepository(ItineraryDbContext context)
        {
            _context = context;
        }

        public async Task<Itinerary?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            var itinerary = await _context.Itineraries
                .Include(i => i.Stops)
                .Include(i => i.Segments.OrderBy(s => s.SequenceIndex))
                .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

            if (itinerary != null)
                await OrderStopsAsync(new[] { itinerary }, cancellationToken);

            return itinerary;
        }

        public Task<IReadOnlyList<Itinerary>> GetAllAsync(CancellationToken cancellationToken = default)
            => QueryReadOnlyAsync(_context.Itineraries, cancellationToken);

        public Task<IReadOnlyList<Itinerary>> GetByStatusAsync(ItineraryStatus status, CancellationToken cancellationToken = default)
            => QueryReadOnlyAsync(_context.Itineraries.Where(i => i.Status == status), cancellationToken);

        public async Task<IReadOnlyList<Itinerary>> GetPublishedAsync(
            string? theme = null,
            string? geographicArea = null,
            int page = 1,
            int pageSize = 20,
            CancellationToken cancellationToken = default)
        {
            if (page < 1)
                throw new ArgumentOutOfRangeException(nameof(page), "Page must be at least 1.");

            if (pageSize < 1 || pageSize > 100)
                throw new ArgumentOutOfRangeException(nameof(pageSize), "Page size must be between 1 and 100.");

            var query = _context.Itineraries
                .AsNoTracking()
                .Where(i => i.Status == ItineraryStatus.PUBLISHED);

            if (!string.IsNullOrWhiteSpace(theme))
            {
                var normalizedTheme = theme.Trim().ToLower();
                query = query.Where(i => i.Theme != null && i.Theme.ToLower() == normalizedTheme);
            }

            if (!string.IsNullOrWhiteSpace(geographicArea))
            {
                var normalizedArea = geographicArea.Trim().ToLower();
                query = query.Where(i => i.GeographicArea != null && i.GeographicArea.ToLower() == normalizedArea);
            }

            var itineraries = await query
                .Include(i => i.Stops)
                .Include(i => i.Segments.OrderBy(s => s.SequenceIndex))
                .OrderBy(i => i.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            await OrderStopsAsync(itineraries, cancellationToken);
            return itineraries;
        }

        public async Task<Itinerary> AddAsync(Itinerary itinerary, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(itinerary);

            if (itinerary.EditorId <= 0)
                itinerary.EditorId = 1;

            if (!await _context.Editors.AnyAsync(e => e.Id == itinerary.EditorId, cancellationToken))
                _context.Editors.Add(new Editor { Id = itinerary.EditorId, Name = $"Editor {itinerary.EditorId}" });

            var resolvedStops = await ResolveStopsAsync(itinerary.Stops, cancellationToken);
            itinerary.Stops.Clear();
            itinerary.Stops.AddRange(resolvedStops);

            _context.Itineraries.Add(itinerary);
            await _context.SaveChangesAsync(cancellationToken);
            return itinerary;
        }

        public async Task<bool> UpdateAsync(Itinerary itinerary, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(itinerary);

            // Snapshot first: 'itinerary' may be the same tracked instance returned by GetByIdAsync.
            var incomingStops = itinerary.Stops.ToList();

            var persistedStatus = await _context.Itineraries
                .AsNoTracking()
                .Where(i => i.Id == itinerary.Id)
                .Select(i => (ItineraryStatus?)i.Status)
                .FirstOrDefaultAsync(cancellationToken);

            if (persistedStatus is null)
                return false;

            if (persistedStatus == ItineraryStatus.PUBLISHED)
            {
                throw new Exceptions.ItineraryStateConflictException(
                    $"Itinerary {itinerary.Id} is PUBLISHED and immutable; it cannot be modified.");
            }

            var existing = await _context.Itineraries
                .Include(i => i.Stops)
                .FirstOrDefaultAsync(i => i.Id == itinerary.Id, cancellationToken);

            if (existing == null)
                return false;

            existing.Title = itinerary.Title;
            existing.Description = itinerary.Description;
            existing.Theme = itinerary.Theme;
            existing.Status = itinerary.Status;
            existing.PublishedAt = itinerary.PublishedAt;
            existing.GeographicArea = itinerary.GeographicArea;
            // CreatedAt / UpdatedAt are managed by ItineraryDbContext.

            var resolvedStops = await ResolveStopsAsync(incomingStops, cancellationToken);
            existing.Stops.Clear();
            existing.Stops.AddRange(resolvedStops);

            // ParticipationStatus has a private setter (domain-controlled): copy it through the change tracker.
            // Done after the stop list is resolved, because Entry() runs change detection on the graph.
            _context.Entry(existing).Property(i => i.ParticipationStatus).CurrentValue = itinerary.ParticipationStatus;

            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }

        public async Task<bool> UpdateParticipationStatusAsync(
            Itinerary itinerary,
            ParticipationHistory? historyEntry = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(itinerary);

            // Usually the same tracked instance returned by GetByIdAsync; otherwise load the tracked row.
            var existing = await _context.Itineraries
                .FirstOrDefaultAsync(i => i.Id == itinerary.Id, cancellationToken);

            if (existing == null)
                return false;

            // Only ParticipationStatus is written: Status, PublishedAt, content and stops are never touched,
            // so this is allowed on PUBLISHED (otherwise immutable) itineraries. UpdatedAt is set by the DbContext.
            _context.Entry(existing).Property(i => i.ParticipationStatus).CurrentValue = itinerary.ParticipationStatus;

            if (historyEntry is not null)
                _context.ParticipationHistories.Add(historyEntry);

            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }

        public async Task<IReadOnlyList<ParticipationHistory>> GetParticipationHistoryAsync(
            int itineraryId,
            CancellationToken cancellationToken = default)
        {
            return await _context.ParticipationHistories
                .AsNoTracking()
                .Where(h => h.ItineraryId == itineraryId)
                .OrderBy(h => h.ChangedAtUtc)
                .ThenBy(h => h.Id)
                .ToListAsync(cancellationToken);
        }

        public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
        {
            var existing = await _context.Itineraries.FindAsync(new object[] { id }, cancellationToken);
            if (existing == null)
                return false;

            // ItineraryStops rows are removed by the cascade delete; Stops are shared and kept.
            _context.Itineraries.Remove(existing);
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }

        public Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default)
            => _context.Itineraries.AnyAsync(i => i.Id == id, cancellationToken);

        public async Task<IReadOnlyList<Stop>> GetStopsByItineraryIdAsync(int itineraryId, CancellationToken cancellationToken = default)
        {
            return await _context.ItineraryStops
                .AsNoTracking()
                .Where(j => j.ItineraryId == itineraryId)
                .OrderBy(j => j.Position)
                .Join(
                    _context.Stops.AsNoTracking(),
                    j => j.StopId,
                    s => s.Id,
                    (_, stop) => stop)
                .ToListAsync(cancellationToken);
        }

        public Task<Stop?> GetStopByIdAsync(int stopId, CancellationToken cancellationToken = default)
            => _context.Stops
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == stopId, cancellationToken);

        public async Task<Stop?> UpdateStopAsync(Stop stop, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stop);

            var newName = stop.Name;
            var newDescription = stop.Description;
            var newLocation = stop.Location;

            var existing = await _context.Stops.FindAsync(new object[] { stop.Id }, cancellationToken);
            if (existing is null)
                return null;

            var hasPublished = await _context.ItineraryStops
                .Where(j => j.StopId == existing.Id)
                .Join(
                    _context.Itineraries.Where(i => i.Status == ItineraryStatus.PUBLISHED),
                    j => j.ItineraryId,
                    i => i.Id,
                    (j, _) => j)
                .AnyAsync(cancellationToken);

            if (!hasPublished)
            {
                existing.Name = newName;
                existing.Description = newDescription;
                existing.Location = newLocation;
                await _context.SaveChangesAsync(cancellationToken);
                return existing;
            }

            // Keep Stop1 unchanged for PUBLISHED itineraries; create Stop2 with updated data for DRAFT itineraries.
            await _context.Entry(existing).ReloadAsync(cancellationToken);

            var updatedClone = new Stop
            {
                Name = newName,
                Description = newDescription,
                Location = newLocation
            };

            await ExecuteInTransactionAsync(async ct =>
            {
                _context.Stops.Add(updatedClone);
                await _context.SaveChangesAsync(ct);

                var draftLinks = await _context.ItineraryStops
                    .Where(j => j.StopId == existing.Id)
                    .Join(
                        _context.Itineraries.Where(i => i.Status == ItineraryStatus.DRAFT),
                        j => j.ItineraryId,
                        i => i.Id,
                        (j, _) => j)
                    .ToListAsync(ct);

                foreach (var link in draftLinks)
                {
                    _context.ItineraryStops.Remove(link);
                    _context.ItineraryStops.Add(new ItineraryStop
                    {
                        ItineraryId = link.ItineraryId,
                        StopId = updatedClone.Id,
                        Position = link.Position
                    });
                }

                await _context.SaveChangesAsync(ct);
            }, cancellationToken);

            return updatedClone;
        }

        private async Task<IReadOnlyList<Itinerary>> QueryReadOnlyAsync(
            IQueryable<Itinerary> query, CancellationToken cancellationToken)
        {
            var itineraries = await query
                .AsNoTracking()
                .Include(i => i.Stops)
                .Include(i => i.Segments.OrderBy(s => s.SequenceIndex))
                .OrderBy(i => i.Id)
                .ToListAsync(cancellationToken);

            await OrderStopsAsync(itineraries, cancellationToken);
            return itineraries;
        }

        /// <summary>
        /// Sorts each itinerary's Stops by the Position stored in the join table
        /// (EF cannot order a skip navigation by a join-entity column inside Include).
        /// </summary>
        private async Task OrderStopsAsync(IReadOnlyCollection<Itinerary> itineraries, CancellationToken cancellationToken)
        {
            if (itineraries.Count == 0)
                return;

            var ids = itineraries.Select(i => i.Id).ToList();

            var positions = await _context.ItineraryStops
                .AsNoTracking()
                .Where(j => ids.Contains(j.ItineraryId))
                .Select(j => new { j.ItineraryId, j.StopId, j.Position })
                .ToListAsync(cancellationToken);

            var lookup = positions.ToDictionary(p => (p.ItineraryId, p.StopId), p => p.Position);

            foreach (var itinerary in itineraries)
            {
                itinerary.Stops.Sort((a, b) =>
                    lookup.GetValueOrDefault((itinerary.Id, a.Id), int.MaxValue)
                        .CompareTo(lookup.GetValueOrDefault((itinerary.Id, b.Id), int.MaxValue)));
            }
        }

        /// <summary>
        /// Maps incoming stops to tracked instances: new stops (Id == 0) are kept as-is and will be inserted;
        /// existing stops are loaded from the database and their values updated, so they are linked, not duplicated.
        /// </summary>
        private async Task<List<Stop>> ResolveStopsAsync(IEnumerable<Stop> stops, CancellationToken cancellationToken)
        {
            var incoming = stops.ToList();

            if (incoming.Select(s => s.Id).Where(id => id != 0).GroupBy(id => id).Any(g => g.Count() > 1)
                || incoming.Where(s => s.Id == 0).Distinct().Count() != incoming.Count(s => s.Id == 0))
            {
                throw new InvalidOperationException("The same stop cannot appear more than once in an itinerary.");
            }

            var existingIds = incoming.Where(s => s.Id != 0).Select(s => s.Id).ToList();

            var existingStops = existingIds.Count == 0
                ? new Dictionary<int, Stop>()
                : await _context.Stops
                    .Where(s => existingIds.Contains(s.Id))
                    .ToDictionaryAsync(s => s.Id, cancellationToken);

            var result = new List<Stop>(incoming.Count);
            foreach (var stop in incoming)
            {
                if (stop.Id == 0)
                {
                    result.Add(stop);
                    continue;
                }

                if (!existingStops.TryGetValue(stop.Id, out var tracked))
                    throw new KeyNotFoundException($"Stop with Id {stop.Id} does not exist.");

                var isLinkOnlyStub = string.IsNullOrEmpty(stop.Name)
                    && string.IsNullOrEmpty(stop.Description)
                    && stop.Location.Address is null;

                if (!ReferenceEquals(tracked, stop) && !isLinkOnlyStub)
                {
                    tracked.Name = stop.Name;
                    tracked.Description = stop.Description;
                    tracked.Location = stop.Location;
                }

                result.Add(tracked);
            }

            return result;
        }

        /// <summary>Looking up the matching ItineraryStops join record, deleting it while recording its position,
        /// decrementing the Position of all subsequent stops in that itinerary by one to compact the sequence
        /// and returning true if removed or false if not found.</summary>
        public async Task<bool> RemoveStopAssociationAsync(
    int itineraryId,
    int stopId,
    CancellationToken cancellationToken = default)
        {
            var association = await _context.ItineraryStops
                .FirstOrDefaultAsync(j => j.ItineraryId == itineraryId && j.StopId == stopId, cancellationToken);

            if (association is null)
                return false;

            _context.ItineraryStops.Remove(association);

            var trackedItinerary = _context.ChangeTracker.Entries<Itinerary>()
                .FirstOrDefault(e => e.Entity.Id == itineraryId)?.Entity;
            trackedItinerary?.Stops.RemoveAll(s => s.Id == stopId);

            var remainingAssociations = await _context.ItineraryStops
                .Where(j => j.ItineraryId == itineraryId && j.StopId != stopId)
                .OrderBy(j => j.Position)
                .ToListAsync(cancellationToken);

            for (var i = 0; i < remainingAssociations.Count; i++)
            {
                remainingAssociations[i].Position = i;
            }

            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }

        public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(action);

            if (!_context.Database.IsRelational())
            {
                await action(cancellationToken);
                return;
            }

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            await action(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        public async Task ReplaceSegmentsAsync(
            int itineraryId,
            IReadOnlyList<Segment> segments,
            CancellationToken cancellationToken = default)
        {
            var existing = await _context.Segments
                .Where(s => s.ItineraryId == itineraryId)
                .ToListAsync(cancellationToken);

            _context.Segments.RemoveRange(existing);

            foreach (var segment in segments)
                segment.ItineraryId = itineraryId;

            await _context.Segments.AddRangeAsync(segments, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
        }
    }
}
