using System.ComponentModel.DataAnnotations;
using InteractiveItinerary.DTO;
using InteractiveItinerary.Entities;
using InteractiveItinerary.Events;
using InteractiveItinerary.Repositories;

namespace InteractiveItinerary.Services
{
    public class ItineraryService : IItineraryService
    {
        private readonly IItineraryRepository _itineraryRepository;
        private readonly ISegmentRouter? _segmentRouter;
        private readonly IItineraryEventPublisher? _eventPublisher;

        public ItineraryService(
            IItineraryRepository itineraryRepository,
            ISegmentRouter? segmentRouter = null,
            IItineraryEventPublisher? eventPublisher = null)
        {
            _itineraryRepository = itineraryRepository;
            _segmentRouter = segmentRouter;
            _eventPublisher = eventPublisher;
        }

        public async Task<ItineraryDTO> CreateDraftAsync(
            CreateItineraryDTO dto,
            int editorId = 1,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(dto);
            ValidateDataAnnotations(dto);

            if (editorId <= 0)
                throw new ArgumentOutOfRangeException(nameof(editorId), "Editor ID must be a positive integer.");

            var itinerary = new Itinerary
            {
                EditorId = editorId,
                Title = dto.Title,
                Description = dto.Description,
                Theme = dto.Theme,
                GeographicArea = dto.GeographicArea,
                Status = ItineraryStatus.DRAFT
            };

            var saved = await _itineraryRepository.AddAsync(itinerary, cancellationToken);
            return new ItineraryDTO(saved);
        }

        public async Task<ItineraryDTO?> GetByIdAsync(
            int id,
            bool includeDrafts = true,
            int editorId = 1,
            CancellationToken cancellationToken = default)
        {
            var itinerary = await LoadVisibleItineraryAsync(id, includeDrafts, editorId, cancellationToken);
            return itinerary is null ? null : new ItineraryDTO(itinerary);
        }

        public async Task<IReadOnlyList<ItineraryDTO>> GetPublishedAsync(
            string? theme = null,
            string? geographicArea = null,
            int page = 1,
            int pageSize = 20,
            CancellationToken cancellationToken = default)
        {
            var itineraries = await _itineraryRepository.GetPublishedAsync(
                theme, geographicArea, page, pageSize, cancellationToken);

            return itineraries.Select(i => new ItineraryDTO(i)).ToList();
        }

        public async Task<ItineraryDTO> AddStopAsync(
            int itineraryId,
            int stopId,
            int editorId = 1,
            CancellationToken cancellationToken = default)
        {
            if (stopId <= 0)
                throw new ArgumentOutOfRangeException(nameof(stopId), "Stop ID must be a positive integer.");

            var itinerary = await LoadOwnedItineraryAsync(itineraryId, editorId, cancellationToken);
            var existingStop = await _itineraryRepository.GetStopByIdAsync(stopId, cancellationToken)
                ?? throw new KeyNotFoundException($"Stop with Id {stopId} does not exist.");

            itinerary.EnsureNoDuplicateCoordinates(existingStop.Location.Latitude, existingStop.Location.Longitude);
            itinerary.AddStop(new Stop { Id = stopId });

            await _itineraryRepository.UpdateAsync(itinerary, cancellationToken);
            await RecalculateSegmentsAsync(itinerary, cancellationToken);
            return new ItineraryDTO(itinerary);
        }

        public async Task<StopDTO> AddStopAsync(
            int itineraryId,
            StopRequestDTO dto,
            int editorId = 1,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(dto);
            ValidateStopRequest(dto);

            var itinerary = await LoadOwnedItineraryAsync(itineraryId, editorId, cancellationToken);

            var stop = new Stop
            {
                Name = dto.Name,
                Description = dto.Description,
                Location = new Location(dto.Latitude, dto.Longitude, dto.Address)
            };

            itinerary.AddStop(stop);
            await _itineraryRepository.UpdateAsync(itinerary, cancellationToken);
            await RecalculateSegmentsAsync(itinerary, cancellationToken);
            return new StopDTO(stop);
        }

        public async Task<StopDTO> UpdateStopAsync(
            int itineraryId,
            int stopId,
            StopRequestDTO dto,
            int editorId = 1,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(dto);
            ValidateStopRequest(dto);

            var itinerary = await LoadOwnedItineraryAsync(itineraryId, editorId, cancellationToken);
            var stop = itinerary.EditStop(stopId, dto.Name, dto.Description, new Location(dto.Latitude, dto.Longitude, dto.Address));

            var savedStop = await _itineraryRepository.UpdateStopAsync(stop, cancellationToken)
                ?? throw new KeyNotFoundException($"Stop with Id {stopId} does not exist.");

            var refreshed = await LoadItineraryAsync(itineraryId, cancellationToken);
            await RecalculateSegmentsAsync(refreshed, cancellationToken);
            return new StopDTO(savedStop);
        }

        public async Task<IReadOnlyList<StopDTO>?> GetStopsAsync(
            int itineraryId,
            bool includeDrafts = true,
            int editorId = 1,
            CancellationToken cancellationToken = default)
        {
            var itinerary = await LoadVisibleItineraryAsync(itineraryId, includeDrafts, editorId, cancellationToken);
            return itinerary?.Stops.Select(s => new StopDTO(s)).ToList();
        }

        public async Task<StopDTO?> GetStopByIdAsync(
            int itineraryId,
            int stopId,
            bool includeDrafts = true,
            int editorId = 1,
            CancellationToken cancellationToken = default)
        {
            var itinerary = await LoadVisibleItineraryAsync(itineraryId, includeDrafts, editorId, cancellationToken);
            if (itinerary is null)
                return null;

            var stop = itinerary.Stops.FirstOrDefault(s => s.Id == stopId);
            return stop is null ? null : new StopDTO(stop);
        }

        public async Task<IReadOnlyList<SegmentDTO>?> GetSegmentsAsync(
            int itineraryId,
            bool includeDrafts = true,
            int editorId = 1,
            CancellationToken cancellationToken = default)
        {
            var itinerary = await LoadVisibleItineraryAsync(itineraryId, includeDrafts, editorId, cancellationToken);
            return itinerary?.Segments
                .OrderBy(s => s.SequenceIndex)
                .Select(s => new SegmentDTO(s))
                .ToList();
        }

        public async Task RemoveStopAsync(
            int itineraryId,
            int stopId,
            int editorId = 1,
            CancellationToken cancellationToken = default)
        {
            var itinerary = await LoadOwnedItineraryAsync(itineraryId, editorId, cancellationToken);
            itinerary.RemoveStop(stopId);

            var removed = await _itineraryRepository.RemoveStopAssociationAsync(itineraryId, stopId, cancellationToken);
            if (!removed)
                throw new KeyNotFoundException($"Stop with Id {stopId} is not associated with itinerary {itineraryId}.");

            await RecalculateSegmentsAsync(itinerary, cancellationToken);
        }

        public async Task<IReadOnlyList<StopDTO>> ReorderStopsAsync(
            int itineraryId,
            IReadOnlyList<int> stopIds,
            int editorId = 1,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stopIds);

            IReadOnlyList<StopDTO> result = Array.Empty<StopDTO>();

            await _itineraryRepository.ExecuteInTransactionAsync(async ct =>
            {
                var itinerary = await LoadOwnedItineraryAsync(itineraryId, editorId, ct);
                itinerary.ReorderStops(stopIds);
                await _itineraryRepository.UpdateAsync(itinerary, ct);
                await RecalculateSegmentsAsync(itinerary, ct);

                result = itinerary.Stops.Select(s => new StopDTO(s)).ToList();
            }, cancellationToken);

            return result;
        }

        public async Task<ItineraryDTO> PublishAsync(
            int itineraryId,
            int editorId = 1,
            CancellationToken cancellationToken = default)
        {
            ItineraryDTO? result = null;

            await _itineraryRepository.ExecuteInTransactionAsync(async ct =>
            {
                var itinerary = await LoadOwnedItineraryAsync(itineraryId, editorId, ct);
                itinerary.Publish();
                await _itineraryRepository.UpdateAsync(itinerary, ct);
                result = new ItineraryDTO(itinerary);
            }, cancellationToken);

            return result!;
        }

        public async Task<ItineraryDTO> SetParticipationAsync(
            int itineraryId,
            bool isOpen,
            int editorId = 1,
            CancellationToken cancellationToken = default)
        {
            ItineraryDTO? result = null;
            ItineraryOpenedForParticipation? openedEvent = null;

            await _itineraryRepository.ExecuteInTransactionAsync(async ct =>
            {
                var itinerary = await LoadOwnedItineraryAsync(itineraryId, editorId, ct);
                var previousStatus = itinerary.ParticipationStatus;

                if (isOpen)
                    openedEvent = itinerary.OpenParticipation();
                else
                    itinerary.CloseParticipation();

                var historyEntry = new ParticipationHistory
                {
                    ItineraryId = itinerary.Id,
                    EditorId = editorId,
                    PreviousStatus = previousStatus,
                    NewStatus = itinerary.ParticipationStatus,
                    ChangedAtUtc = openedEvent?.OccurredAtUtc ?? itinerary.UpdatedAt
                };

                // UpdateAsync rejects PUBLISHED itineraries (content lock), so only the participation status is persisted.
                if (!await _itineraryRepository.UpdateParticipationStatusAsync(itinerary, historyEntry, ct))
                    throw new KeyNotFoundException($"Itinerary with Id {itineraryId} does not exist.");

                result = new ItineraryDTO(itinerary);
            }, cancellationToken);

            // Observers are notified only after the new state has been committed.
            if (openedEvent is not null && _eventPublisher is not null)
                await _eventPublisher.NotifyItineraryOpenedAsync(openedEvent, cancellationToken);

            return result!;
        }

        private async Task RecalculateSegmentsAsync(Itinerary itinerary, CancellationToken cancellationToken)
        {
            var segments = new List<Segment>(Math.Max(0, itinerary.Stops.Count - 1));

            for (var i = 0; i < itinerary.Stops.Count - 1; i++)
            {
                var from = itinerary.Stops[i];
                var to = itinerary.Stops[i + 1];

                var route = _segmentRouter is not null
                    ? await _segmentRouter.CalculateSegmentAsync(from.Location, to.Location, cancellationToken)
                    : OsrmSegmentRouter.EstimateFallback(from.Location, to.Location);

                segments.Add(new Segment
                {
                    ItineraryId = itinerary.Id,
                    SequenceIndex = i,
                    FromStopId = from.Id,
                    ToStopId = to.Id,
                    DistanceMeters = route.DistanceMeters,
                    DurationSeconds = route.DurationSeconds,
                    Polyline = route.Polyline,
                    IsEstimatedFallback = route.IsEstimatedFallback
                });
            }

            await _itineraryRepository.ReplaceSegmentsAsync(itinerary.Id, segments, cancellationToken);
        }

        private async Task<Itinerary?> LoadVisibleItineraryAsync(
            int itineraryId,
            bool includeDrafts,
            int editorId,
            CancellationToken cancellationToken)
        {
            var itinerary = await _itineraryRepository.GetByIdAsync(itineraryId, cancellationToken);
            if (itinerary is null)
                return null;

            if (itinerary.Status != ItineraryStatus.PUBLISHED && (!includeDrafts || itinerary.EditorId != editorId))
                return null;

            return itinerary;
        }

        private async Task<Itinerary> LoadOwnedItineraryAsync(
            int itineraryId,
            int editorId,
            CancellationToken cancellationToken)
        {
            var itinerary = await LoadItineraryAsync(itineraryId, cancellationToken);
            itinerary.EnsureOwnedBy(editorId);
            return itinerary;
        }

        private async Task<Itinerary> LoadItineraryAsync(int itineraryId, CancellationToken cancellationToken)
        {
            return await _itineraryRepository.GetByIdAsync(itineraryId, cancellationToken)
                ?? throw new KeyNotFoundException($"Itinerary with Id {itineraryId} does not exist.");
        }

        private static void ValidateDataAnnotations(object dto)
        {
            var results = new List<ValidationResult>();
            if (!Validator.TryValidateObject(dto, new ValidationContext(dto), results, validateAllProperties: true))
                throw new ArgumentException(results[0].ErrorMessage, nameof(dto));
        }

        private static void ValidateStopRequest(StopRequestDTO dto)
        {
            var results = new List<ValidationResult>();
            if (Validator.TryValidateObject(dto, new ValidationContext(dto), results, validateAllProperties: true))
                return;

            var first = results[0];
            var isCoordinate = first.MemberNames.Any(m =>
                m is nameof(StopRequestDTO.Latitude) or nameof(StopRequestDTO.Longitude));

            if (isCoordinate)
                throw new ArgumentOutOfRangeException(nameof(dto), first.ErrorMessage);

            throw new ArgumentException(first.ErrorMessage, nameof(dto));
        }
    }
}
