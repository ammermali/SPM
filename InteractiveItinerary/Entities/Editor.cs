using System.ComponentModel.DataAnnotations;

namespace InteractiveItinerary.Entities
{
    public class Editor
    {
        [Key]
        public int Id { get; set; }

        [Required(AllowEmptyStrings = false)]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        public List<Itinerary> Itineraries { get; set; } = new();
    }
}
