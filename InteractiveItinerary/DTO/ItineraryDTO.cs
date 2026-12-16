using System.ComponentModel.DataAnnotations;
using InteractiveItinerary.Entities;

namespace InteractiveItinerary.DTO
{
    public class ItineraryDTO
    {
        public int Id { get; set; }

        public int EditorId { get; set; }

        [MaxLength(200, ErrorMessage = "Title cannot exceed 200 characters.")]
        public string? Title { get; set; }

        [MaxLength(2000, ErrorMessage = "Description cannot exceed 2000 characters.")]
        public string? Description { get; set; }

        [MaxLength(200, ErrorMessage = "Theme cannot exceed 200 characters.")]
        public string? Theme { get; set; }

        public List<int> Stops { get; set; } = new List<int>();

        public List<SegmentDTO> Segments { get; set; } = new List<SegmentDTO>();

        public ItineraryStatus Status { get; set; } = ItineraryStatus.DRAFT;

        public ParticipationStatus ParticipationStatus { get; set; } = ParticipationStatus.CLOSED;

        public bool IsOpenForParticipation { get; set; }

        public DateTime CreatedAt { get; set; }

        public DateTime UpdatedAt { get; set; }

        public DateTime? PublishedAt { get; set; }

        [MaxLength(200, ErrorMessage = "Geographic area cannot exceed 200 characters.")]
        public string? GeographicArea { get; set; }

        public ItineraryDTO()
        {
        }

        public ItineraryDTO(Itinerary itinerary)
        {
            Id = itinerary.Id;
            EditorId = itinerary.EditorId;
            Title = itinerary.Title;
            Description = itinerary.Description;
            Theme = itinerary.Theme;
            Stops = itinerary.Stops.Select(s => s.Id).ToList();
            Segments = itinerary.Segments
                .OrderBy(s => s.SequenceIndex)
                .Select(s => new SegmentDTO(s))
                .ToList();
            Status = itinerary.Status;
            ParticipationStatus = itinerary.ParticipationStatus;
            IsOpenForParticipation = itinerary.IsOpenForParticipation;
            CreatedAt = itinerary.CreatedAt;
            UpdatedAt = itinerary.UpdatedAt;
            PublishedAt = itinerary.PublishedAt;
            GeographicArea = itinerary.GeographicArea;
        }
    }
}
