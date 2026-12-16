using InteractiveItinerary.Entities;

namespace InteractiveItinerary.DTO
{
    public sealed record LocationDTO(double Latitude, double Longitude, string Address);

    public class ExperienceDTO
    {
        public int Id { get; set; }

        public int ItineraryId { get; set; }

        public int FromStopId { get; set; }

        public int ToStopId { get; set; }

        public int OperatorId { get; set; }

        public string Title { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public LocationDTO Location { get; set; } = new(0, 0, string.Empty);

        public decimal PriceIndication { get; set; }

        public double DetourDurationSeconds { get; set; }

        public string Status { get; set; } = ExperienceStatus.PENDING.ToString();

        public DateTime CreatedAt { get; set; }

        public ExperienceDTO()
        {
        }

        public ExperienceDTO(Experience experience)
        {
            Id = experience.Id;
            ItineraryId = experience.ItineraryId;
            FromStopId = experience.FromStopId;
            ToStopId = experience.ToStopId;
            OperatorId = experience.OperatorId;
            Title = experience.Title;
            Description = experience.Description;
            Location = new LocationDTO(
                experience.Location.Latitude,
                experience.Location.Longitude,
                experience.Location.Address);
            PriceIndication = experience.PriceIndication;
            DetourDurationSeconds = experience.DetourDurationSeconds;
            Status = experience.Status.ToString();
            CreatedAt = experience.CreatedAt;
        }
    }
}
