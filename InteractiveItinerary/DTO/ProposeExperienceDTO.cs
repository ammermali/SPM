namespace InteractiveItinerary.DTO
{
    /// <summary>
    /// Request payload for <c>POST /api/itineraries/{id}/experiences</c>.
    /// Properties are nullable so missing JSON fields are reported together in the 400 validation response.
    /// </summary>
    public class ProposeExperienceDTO
    {
        public int? FromStopId { get; set; }

        public int? ToStopId { get; set; }

        public string? Title { get; set; }

        public string? Description { get; set; }

        public double? Latitude { get; set; }

        public double? Longitude { get; set; }

        public string? Address { get; set; }

        public decimal? PriceIndication { get; set; }
    }
}
