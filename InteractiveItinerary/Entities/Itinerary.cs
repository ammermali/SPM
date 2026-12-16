using System.ComponentModel.DataAnnotations;
using InteractiveItinerary.Events;
using InteractiveItinerary.Exceptions;

namespace InteractiveItinerary.Entities
{
    public class Itinerary
    {
        [Key]
        public int Id { get; set; }

        [MaxLength(200, ErrorMessage = "Title cannot exceed 200 characters.")]
        public string? Title { get; set; }

        [MaxLength(2000, ErrorMessage = "Description cannot exceed 2000 characters.")]
        public string? Description { get; set; }

        [MaxLength(200, ErrorMessage = "Theme cannot exceed 200 characters.")]
        public string? Theme { get; set; }

        public List<Stop> Stops { get; set; } = new List<Stop>();

        [Required(ErrorMessage = "Status is required.")]
        [EnumDataType(typeof(ItineraryStatus), ErrorMessage = "Status must be DRAFT or PUBLISHED.")]
        public ItineraryStatus Status { get; set; } = ItineraryStatus.DRAFT;

        [Required(ErrorMessage = "Participation status is required.")]
        [EnumDataType(typeof(ParticipationStatus), ErrorMessage = "Participation status must be CLOSED or OPEN.")]
        public ParticipationStatus ParticipationStatus { get; private set; } = ParticipationStatus.CLOSED;

        /// <summary>True when the itinerary is open for participation (computed, not persisted).</summary>
        public bool IsOpenForParticipation => ParticipationStatus == ParticipationStatus.OPEN;

        /// <summary>
        /// True when proposals may be submitted: the itinerary must be PUBLISHED and OPEN for participation (computed, not persisted).
        /// </summary>
        public bool CanAcceptProposals => Status == ItineraryStatus.PUBLISHED && ParticipationStatus == ParticipationStatus.OPEN;

        /// <summary>Set automatically (UTC) when the itinerary is first saved.</summary>
        [Required]
        public DateTime CreatedAt { get; set; }

        /// <summary>Set automatically (UTC) every time the itinerary or its stop list changes.</summary>
        [Required]
        public DateTime UpdatedAt { get; set; }

        /// <summary>Set automatically (UTC) when the itinerary transitions from DRAFT to PUBLISHED.</summary>
        public DateTime? PublishedAt { get; set; }

        [MaxLength(200, ErrorMessage = "Geographic area cannot exceed 200 characters.")]
        public string? GeographicArea { get; set; }

        public int EditorId { get; set; } = 1;
        public Editor? Editor { get; set; }

        public List<Segment> Segments { get; set; } = new();

        public void EnsureOwnedBy(int editorId)
        {
            if (EditorId != editorId)
            {
                throw new UnauthorizedAccessException(
                    $"Editor {editorId} is not authorized to access or modify itinerary {Id}.");
            }
        }

        /// <summary>
        /// Adds a stop to this draft itinerary, enforcing DRAFT status and uniqueness within the route.
        /// </summary>
        public void AddStop(Stop stop)
        {
            ArgumentNullException.ThrowIfNull(stop);
            EnsureDraft("add stops to");

            if ((stop.Id > 0 && Stops.Any(s => s.Id == stop.Id)) || (stop.Id == 0 && Stops.Contains(stop)))
                throw new InvalidOperationException($"Stop with Id {stop.Id} is already in itinerary {Id}.");

            if (stop.Location.Address is not null)
                EnsureNoDuplicateCoordinates(stop.Location.Latitude, stop.Location.Longitude);

            Stops.Add(stop);
        }

        /// <summary>
        /// Updates an existing stop belonging to this draft itinerary.
        /// </summary>
        public Stop EditStop(int stopId, string name, string description, Location location)
        {
            EnsureDraft("edit stops on");

            var stop = Stops.FirstOrDefault(s => s.Id == stopId)
                ?? throw new KeyNotFoundException($"Stop with Id {stopId} is not part of itinerary {Id}.");

            EnsureNoDuplicateCoordinates(location.Latitude, location.Longitude, stop);

            stop.Name = name;
            stop.Description = description;
            stop.Location = location;
            return stop;
        }

        /// <summary>
        /// Removes a stop association from this draft itinerary.
        /// </summary>
        public void RemoveStop(int stopId)
        {
            EnsureDraft("remove stops from");

            var stop = Stops.FirstOrDefault(s => s.Id == stopId)
                ?? throw new KeyNotFoundException($"Stop with Id {stopId} is not associated with itinerary {Id}.");

            Stops.Remove(stop);
        }

        /// <summary>
        /// Reorders the stops currently linked to this draft itinerary according to <paramref name="stopIds"/>.
        /// </summary>
        public void ReorderStops(IReadOnlyList<int> stopIds)
        {
            ArgumentNullException.ThrowIfNull(stopIds);
            EnsureDraft("reorder stops on");

            if (stopIds.Count == 0)
                throw new ArgumentException("The stop sequence cannot be empty.", nameof(stopIds));

            if (stopIds.Distinct().Count() != stopIds.Count)
                throw new InvalidOperationException("The stop sequence cannot contain duplicate stop IDs.");

            if (stopIds.Count != Stops.Count)
            {
                throw new InvalidOperationException(
                    "The stop sequence must contain all stops currently linked to this itinerary without adding or omitting stops.");
            }

            var stopsById = Stops.ToDictionary(s => s.Id);
            var reorderedStops = new List<Stop>(stopIds.Count);

            foreach (var stopId in stopIds)
            {
                if (!stopsById.TryGetValue(stopId, out var stop))
                {
                    throw new InvalidOperationException(
                        $"Stop with Id {stopId} is not linked to itinerary {Id}.");
                }

                reorderedStops.Add(stop);
            }

            Stops.Clear();
            Stops.AddRange(reorderedStops);
        }

        /// <summary>
        /// Validates publishing preconditions and transitions this itinerary from DRAFT to PUBLISHED.
        /// Collects all unmet preconditions before throwing <see cref="PublishValidationException"/>.
        /// Once published, the itinerary becomes immutable (it cannot be edited, though it can be deleted).
        /// </summary>
        public void Publish()
        {
            EnsureDraft("publish");

            var errors = new List<string>();

            if (string.IsNullOrWhiteSpace(Title))
                errors.Add("Itinerary must have a title before publishing.");

            if (string.IsNullOrWhiteSpace(Theme))
                errors.Add("Itinerary must have a theme before publishing.");

            if (string.IsNullOrWhiteSpace(Description))
                errors.Add("Itinerary must have a description before publishing.");

            if (Stops.Count < 2)
                errors.Add("Itinerary must have at least 2 stops before publishing.");

            if (Stops.Where(s => s.Id > 0).Select(s => s.Id).Distinct().Count() != Stops.Count(s => s.Id > 0))
                errors.Add("Itinerary cannot contain duplicate stops.");

            if (Stops.Select(s => (s.Location.Latitude, s.Location.Longitude)).Distinct().Count() != Stops.Count)
                errors.Add("Itinerary cannot contain stops with duplicate coordinates.");

            if (errors.Count > 0)
                throw new PublishValidationException(errors);

            Status = ItineraryStatus.PUBLISHED;
            PublishedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Opens this PUBLISHED itinerary for participation and returns the resulting domain event.
        /// Never changes <see cref="Status"/> or <see cref="PublishedAt"/>.
        /// </summary>
        /// <exception cref="ItineraryStateConflictException">The itinerary is not PUBLISHED or is already OPEN.</exception>
        public ItineraryOpenedForParticipation OpenParticipation()
        {
            EnsurePublished("open participation on");

            if (ParticipationStatus == ParticipationStatus.OPEN)
            {
                throw new ItineraryStateConflictException(
                    $"Itinerary {Id} is already open for participation.");
            }

            var now = DateTime.UtcNow;
            ParticipationStatus = ParticipationStatus.OPEN;
            UpdatedAt = now;

            return new ItineraryOpenedForParticipation(Id, EditorId, now);
        }

        /// <summary>
        /// Closes participation on this PUBLISHED itinerary. Never changes <see cref="Status"/> or <see cref="PublishedAt"/>.
        /// </summary>
        /// <exception cref="ItineraryStateConflictException">The itinerary is not PUBLISHED or is already CLOSED.</exception>
        public void CloseParticipation()
        {
            EnsurePublished("close participation on");

            if (ParticipationStatus == ParticipationStatus.CLOSED)
            {
                throw new ItineraryStateConflictException(
                    $"Itinerary {Id} is already closed for participation.");
            }

            ParticipationStatus = ParticipationStatus.CLOSED;
            UpdatedAt = DateTime.UtcNow;
        }

        /// <summary>
        /// Guard for proposal submission: the itinerary must be PUBLISHED and OPEN for participation.
        /// </summary>
        /// <exception cref="ItineraryStateConflictException">Proposals cannot currently be accepted.</exception>
        public void EnsureOpenForParticipation()
        {
            if (!CanAcceptProposals)
            {
                throw new ItineraryStateConflictException(
                    $"Itinerary {Id} is not accepting proposals (status: {Status}, participation: {ParticipationStatus}); " +
                    "it must be PUBLISHED and OPEN for participation.");
            }
        }

        /// <summary>Ensures no other stop in this itinerary already has the given coordinates.</summary>
        public void EnsureNoDuplicateCoordinates(double latitude, double longitude, Stop? excludeStop = null)
        {
            if (Stops.Any(s => !ReferenceEquals(s, excludeStop)
                && s.Location.Latitude == latitude
                && s.Location.Longitude == longitude))
            {
                throw new InvalidOperationException(
                    $"Itinerary {Id} already contains a stop at coordinates ({latitude}, {longitude}).");
            }
        }

        private void EnsureDraft(string operation)
        {
            if (Status != ItineraryStatus.DRAFT)
            {
                throw new ItineraryStateConflictException(
                    $"Cannot {operation} itinerary {Id} because its status is {Status}; only DRAFT itineraries can be modified.");
            }
        }

        private void EnsurePublished(string operation)
        {
            if (Status != ItineraryStatus.PUBLISHED)
            {
                throw new ItineraryStateConflictException(
                    $"Cannot {operation} itinerary {Id} because its status is {Status}; only PUBLISHED itineraries can change participation.");
            }
        }
    }
}
