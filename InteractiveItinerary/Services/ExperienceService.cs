using InteractiveItinerary.DTO;
using InteractiveItinerary.Entities;
using InteractiveItinerary.Exceptions;
using InteractiveItinerary.Repositories;

namespace InteractiveItinerary.Services
{
    public class ExperienceService : IExperienceService
    {
        public const double DefaultMaxDetourSeconds = 1800.0;

        private readonly IItineraryRepository _itineraryRepository;
        private readonly IExperienceRepository _experienceRepository;
        private readonly ISegmentRouter? _segmentRouter;
        private readonly double _maxDetourSeconds;

        public ExperienceService(
            IItineraryRepository itineraryRepository,
            IExperienceRepository experienceRepository,
            ISegmentRouter? segmentRouter = null,
            double maxDetourSeconds = DefaultMaxDetourSeconds)
        {
            _itineraryRepository = itineraryRepository;
            _experienceRepository = experienceRepository;
            _segmentRouter = segmentRouter;
            _maxDetourSeconds = maxDetourSeconds >= 0 ? maxDetourSeconds : DefaultMaxDetourSeconds;
        }

        public async Task<ExperienceDTO> ProposeAsync(
            int itineraryId,
            ProposeExperienceDTO dto,
            int operatorId,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(dto);

            // 1. Validate all mandatory fields before touching the database (AC04).
            var fieldErrors = new List<string>();
            if (itineraryId <= 0)
                fieldErrors.Add("ItineraryId must be a positive integer.");

            fieldErrors.AddRange(Experience.ValidateProposalFields(
                dto.FromStopId,
                dto.ToStopId,
                dto.Title,
                dto.Description,
                dto.Latitude,
                dto.Longitude,
                dto.Address,
                dto.PriceIndication,
                operatorId));

            if (fieldErrors.Count > 0)
                throw new ExperienceValidationException(fieldErrors);

            // 2. Fetch itinerary (404 if missing).
            var itinerary = await _itineraryRepository.GetByIdAsync(itineraryId, cancellationToken)
                ?? throw new KeyNotFoundException($"Itinerary with Id {itineraryId} does not exist.");

            // 3. Verify open participation (409 if DRAFT or CLOSED, AC05).
            itinerary.EnsureOpenForParticipation();

            // 4. Validate consecutive segment (FromStopId, ToStopId) in ordered stops (AC01).
            var segmentIndex = FindConsecutiveSegmentIndex(itinerary.Stops, dto.FromStopId!.Value, dto.ToStopId!.Value);
            if (segmentIndex < 0)
            {
                throw new ExperienceValidationException(new[]
                {
                    $"Stops ({dto.FromStopId}, {dto.ToStopId}) do not form a consecutive segment in itinerary {itineraryId}."
                });
            }

            var stopA = itinerary.Stops[segmentIndex];
            var stopB = itinerary.Stops[segmentIndex + 1];
            var experienceLocation = new Location(dto.Latitude!.Value, dto.Longitude!.Value, dto.Address!.Trim());

            // 5. Compute detour time Δt(E) = T(A -> E) + T(E -> B) - T(A -> B) and check threshold.
            var persistedSegment = itinerary.Segments
                .FirstOrDefault(s => s.FromStopId == stopA.Id && s.ToStopId == stopB.Id);

            var baselineDuration = persistedSegment is not null
                ? persistedSegment.DurationSeconds
                : await CalculateDurationSecondsAsync(stopA.Location, stopB.Location, cancellationToken);

            var durationToExp = await CalculateDurationSecondsAsync(stopA.Location, experienceLocation, cancellationToken);
            var durationFromExp = await CalculateDurationSecondsAsync(experienceLocation, stopB.Location, cancellationToken);

            var deltaT = Math.Max(0.0, Math.Round(durationToExp + durationFromExp - baselineDuration, 1));
            if (deltaT > _maxDetourSeconds)
            {
                throw new ExperienceValidationException(new[]
                {
                    $"Detour duration ({deltaT:0.#}s) exceeds the maximum allowed threshold ({_maxDetourSeconds:0.#}s)."
                });
            }

            // 6. Create PENDING proposal and persist (AC03).
            var experience = Experience.CreateProposal(
                itineraryId,
                dto.FromStopId,
                dto.ToStopId,
                operatorId,
                dto.Title,
                dto.Description,
                dto.Latitude,
                dto.Longitude,
                dto.Address,
                dto.PriceIndication,
                deltaT);

            var saved = await _experienceRepository.AddAsync(experience, cancellationToken);
            return new ExperienceDTO(saved);
        }

        private static int FindConsecutiveSegmentIndex(IReadOnlyList<Stop> stops, int fromStopId, int toStopId)
        {
            for (var i = 0; i < stops.Count - 1; i++)
            {
                if (stops[i].Id == fromStopId && stops[i + 1].Id == toStopId)
                    return i;
            }

            return -1;
        }

        private async Task<double> CalculateDurationSecondsAsync(
            Location from,
            Location to,
            CancellationToken cancellationToken)
        {
            var route = _segmentRouter is not null
                ? await _segmentRouter.CalculateSegmentAsync(from, to, cancellationToken)
                : OsrmSegmentRouter.EstimateFallback(from, to);

            return route.DurationSeconds;
        }
    }
}
