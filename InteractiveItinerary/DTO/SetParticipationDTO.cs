namespace InteractiveItinerary.DTO
{
    /// <summary>
    /// Request body for <c>PATCH /api/itineraries/{id}/participation</c>.
    /// <see cref="IsOpen"/> is nullable so a missing field can be rejected with 400 Bad Request.
    /// </summary>
    public class SetParticipationDTO
    {
        /// <summary><c>true</c> to open participation, <c>false</c> to close it.</summary>
        public bool? IsOpen { get; set; }
    }
}
