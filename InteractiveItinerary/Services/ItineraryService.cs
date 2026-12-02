using System.ComponentModel.DataAnnotations;
using InteractiveItinerary.DTO;
using InteractiveItinerary.Entities;
using InteractiveItinerary.Repositories;

namespace InteractiveItinerary.Services
{
    public class ItineraryService : IItineraryService
    {
        private readonly IItineraryRepository _itineraryRepository;

        public ItineraryService(IItineraryRepository itineraryRepository)
        {
            _itineraryRepository = itineraryRepository;
        }

        public async Task<ItineraryDTO> CreateDraftAsync(CreateItineraryDTO dto, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(dto);

            var itinerary = new Itinerary
            {
                Title = dto.Title,
                Description = dto.Description,
                Theme = dto.Theme,
                GeographicArea = dto.GeographicArea,
                // Always start as DRAFT; stops are added in a subsequent step.
                Status = ItineraryStatus.DRAFT
            };

            var saved = await _itineraryRepository.AddAsync(itinerary, cancellationToken);
            return new ItineraryDTO(saved);
        }

        public async Task<ItineraryDTO?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            var itinerary = await _itineraryRepository.GetByIdAsync(id, cancellationToken);
            return itinerary is null ? null : new ItineraryDTO(itinerary);
        }

        public async Task<ItineraryDTO> AddStopAsync(int itineraryId, int stopId, CancellationToken cancellationToken = default)
        {
            if (stopId <= 0)
                throw new ArgumentOutOfRangeException(nameof(stopId), "Stop ID must be a positive integer.");

            var itinerary = await LoadItineraryAsync(itineraryId, cancellationToken);
            var existingStop = await _itineraryRepository.GetStopByIdAsync(stopId, cancellationToken)
                ?? throw new KeyNotFoundException($"Stop with Id {stopId} does not exist.");

            itinerary.EnsureNoDuplicateCoordinates(existingStop.Location.Latitude, existingStop.Location.Longitude);
            itinerary.AddStop(new Stop { Id = stopId });

            await _itineraryRepository.UpdateAsync(itinerary, cancellationToken);
            return new ItineraryDTO(itinerary);
        }

        public async Task<StopDTO> AddStopAsync(int itineraryId, StopRequestDTO dto, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(dto);
            ValidateStopRequest(dto);

            var itinerary = await LoadItineraryAsync(itineraryId, cancellationToken);

            var stop = new Stop
            {
                Name = dto.Name,
                Description = dto.Description,
                Location = new Location(dto.Latitude, dto.Longitude, dto.Address)
            };

            itinerary.AddStop(stop);
            await _itineraryRepository.UpdateAsync(itinerary, cancellationToken);
            return new StopDTO(stop);
        }

        public async Task<StopDTO> UpdateStopAsync(int itineraryId, int stopId, StopRequestDTO dto, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(dto);
            ValidateStopRequest(dto);

            var itinerary = await LoadItineraryAsync(itineraryId, cancellationToken);
            var stop = itinerary.EditStop(stopId, dto.Name, dto.Description, new Location(dto.Latitude, dto.Longitude, dto.Address));

            var savedStop = await _itineraryRepository.UpdateStopAsync(stop, cancellationToken)
                ?? throw new KeyNotFoundException($"Stop with Id {stopId} does not exist.");
            return new StopDTO(savedStop);
        }

        public async Task<IReadOnlyList<StopDTO>?> GetStopsAsync(
            int itineraryId,
            bool includeDrafts = true,
            CancellationToken cancellationToken = default)
        {
            var itinerary = await _itineraryRepository.GetByIdAsync(itineraryId, cancellationToken);
            if (itinerary is null || (!includeDrafts && itinerary.Status != ItineraryStatus.PUBLISHED))
                return null;

            return itinerary.Stops.Select(s => new StopDTO(s)).ToList();
        }

        public async Task<StopDTO?> GetStopByIdAsync(
            int itineraryId,
            int stopId,
            bool includeDrafts = true,
            CancellationToken cancellationToken = default)
        {
            var itinerary = await _itineraryRepository.GetByIdAsync(itineraryId, cancellationToken);
            if (itinerary is null || (!includeDrafts && itinerary.Status != ItineraryStatus.PUBLISHED))
                return null;

            var stop = itinerary.Stops.FirstOrDefault(s => s.Id == stopId);
            return stop is null ? null : new StopDTO(stop);
        }

        public async Task RemoveStopAsync(int itineraryId, int stopId, CancellationToken cancellationToken = default)
        {
            var itinerary = await LoadItineraryAsync(itineraryId, cancellationToken);
            itinerary.RemoveStop(stopId);

            var removed = await _itineraryRepository.RemoveStopAssociationAsync(itineraryId, stopId, cancellationToken);
            if (!removed)
                throw new KeyNotFoundException($"Stop with Id {stopId} is not associated with itinerary {itineraryId}.");
        }

        public async Task<IReadOnlyList<StopDTO>> ReorderStopsAsync(
            int itineraryId,
            IReadOnlyList<int> stopIds,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stopIds);

            IReadOnlyList<StopDTO> result = Array.Empty<StopDTO>();

            await _itineraryRepository.ExecuteInTransactionAsync(async ct =>
            {
                var itinerary = await LoadItineraryAsync(itineraryId, ct);
                itinerary.ReorderStops(stopIds);
                await _itineraryRepository.UpdateAsync(itinerary, ct);

                result = itinerary.Stops.Select(s => new StopDTO(s)).ToList();
            }, cancellationToken);

            return result;
        }

        public async Task<ItineraryDTO> PublishAsync(int itineraryId, CancellationToken cancellationToken = default)
        {
            ItineraryDTO? result = null;

            await _itineraryRepository.ExecuteInTransactionAsync(async ct =>
            {
                var itinerary = await LoadItineraryAsync(itineraryId, ct);
                itinerary.Publish();
                await _itineraryRepository.UpdateAsync(itinerary, ct);
                result = new ItineraryDTO(itinerary);
            }, cancellationToken);

            return result!;
        }

        private async Task<Itinerary> LoadItineraryAsync(int itineraryId, CancellationToken cancellationToken)
        {
            return await _itineraryRepository.GetByIdAsync(itineraryId, cancellationToken)
                ?? throw new KeyNotFoundException($"Itinerary with Id {itineraryId} does not exist.");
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
