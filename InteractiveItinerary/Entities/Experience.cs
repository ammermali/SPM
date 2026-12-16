using InteractiveItinerary.Exceptions;

namespace InteractiveItinerary.Entities
{
    /// <summary>
    /// Represents a supplementary experience proposed by an economic <c>Operator</c>
    /// along a consecutive stop pair <c>(FromStopId, ToStopId)</c> of an open published itinerary.
    /// </summary>
    public class Experience
    {
        public int Id { get; set; }

        public int ItineraryId { get; set; }

        public int FromStopId { get; set; }

        public int ToStopId { get; set; }

        public int OperatorId { get; set; }

        public string Title { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public Location Location { get; set; } = new();

        public decimal PriceIndication { get; set; }

        public double DetourDurationSeconds { get; set; }

        public ExperienceStatus Status { get; private set; } = ExperienceStatus.PENDING;

        public DateTime CreatedAt { get; private set; }

        /// <summary>
        /// True only when the experience has been approved and can be selected by tourists (computed, not persisted).
        /// </summary>
        public bool IsSelectableByTourist => Status == ExperienceStatus.APPROVED;

        private Experience()
        {
        }

        /// <summary>
        /// Validates all mandatory proposal fields and collects every shortcoming before returning.
        /// </summary>
        public static IReadOnlyList<string> ValidateProposalFields(
            int? fromStopId,
            int? toStopId,
            string? title,
            string? description,
            double? latitude,
            double? longitude,
            string? address,
            decimal? priceIndication,
            int operatorId = 1)
        {
            var errors = new List<string>();

            if (operatorId <= 0)
                errors.Add("OperatorId must be a positive integer.");

            if (!fromStopId.HasValue || fromStopId.Value <= 0)
                errors.Add("FromStopId is required and must be a positive integer.");

            if (!toStopId.HasValue || toStopId.Value <= 0)
                errors.Add("ToStopId is required and must be a positive integer.");

            if (string.IsNullOrWhiteSpace(title))
                errors.Add("Title is required.");
            else if (title.Trim().Length > 200)
                errors.Add("Title cannot exceed 200 characters.");

            if (string.IsNullOrWhiteSpace(description))
                errors.Add("Description is required.");
            else if (description.Trim().Length > 2000)
                errors.Add("Description cannot exceed 2000 characters.");

            if (!latitude.HasValue)
                errors.Add("Latitude is required.");
            else if (double.IsNaN(latitude.Value) || double.IsInfinity(latitude.Value) || latitude.Value < -90 || latitude.Value > 90)
                errors.Add("Latitude must be between -90 and 90.");

            if (!longitude.HasValue)
                errors.Add("Longitude is required.");
            else if (double.IsNaN(longitude.Value) || double.IsInfinity(longitude.Value) || longitude.Value < -180 || longitude.Value > 180)
                errors.Add("Longitude must be between -180 and 180.");

            if (string.IsNullOrWhiteSpace(address))
                errors.Add("Address is required.");
            else if (address.Trim().Length > 500)
                errors.Add("Address cannot exceed 500 characters.");

            if (!priceIndication.HasValue)
                errors.Add("PriceIndication is required.");
            else if (priceIndication.Value < 0)
                errors.Add("PriceIndication must be greater than or equal to 0.");

            return errors;
        }

        /// <summary>
        /// Creates a new experience proposal, enforcing all mandatory field validations at once
        /// and unconditionally forcing <see cref="ExperienceStatus.PENDING"/>.
        /// </summary>
        public static Experience CreateProposal(
            int itineraryId,
            int? fromStopId,
            int? toStopId,
            int operatorId,
            string? title,
            string? description,
            double? latitude,
            double? longitude,
            string? address,
            decimal? priceIndication,
            double detourDurationSeconds = 0)
        {
            var errors = new List<string>();
            if (itineraryId <= 0)
                errors.Add("ItineraryId must be a positive integer.");

            errors.AddRange(ValidateProposalFields(
                fromStopId, toStopId, title, description,
                latitude, longitude, address, priceIndication, operatorId));

            if (double.IsNaN(detourDurationSeconds) || double.IsInfinity(detourDurationSeconds) || detourDurationSeconds < 0)
                errors.Add("DetourDurationSeconds must be non-negative.");

            if (errors.Count > 0)
                throw new ExperienceValidationException(errors);

            return new Experience
            {
                ItineraryId = itineraryId,
                FromStopId = fromStopId!.Value,
                ToStopId = toStopId!.Value,
                OperatorId = operatorId,
                Title = title!.Trim(),
                Description = description!.Trim(),
                Location = new Location(latitude!.Value, longitude!.Value, address!.Trim()),
                PriceIndication = priceIndication!.Value,
                DetourDurationSeconds = detourDurationSeconds,
                Status = ExperienceStatus.PENDING,
                CreatedAt = DateTime.UtcNow
            };
        }

        /// <summary>
        /// Domain guard ensuring only APPROVED experiences can be selected by tourists.
        /// </summary>
        public void EnsureApprovedForTourist()
        {
            if (!IsSelectableByTourist)
            {
                throw new ItineraryStateConflictException(
                    $"Experience {Id} cannot be selected by a tourist because its status is {Status}; " +
                    "only APPROVED experiences are selectable.");
            }
        }

        public void Approve() => Status = ExperienceStatus.APPROVED;

        public void Reject() => Status = ExperienceStatus.REJECTED;
    }
}
