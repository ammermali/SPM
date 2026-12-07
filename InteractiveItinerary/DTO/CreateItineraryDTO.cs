using System.ComponentModel.DataAnnotations;

namespace InteractiveItinerary.DTO
{
    /// <summary>
    /// Request payload for creating a new draft itinerary.
    /// All four core fields (<c>Title</c>, <c>Description</c>, <c>Theme</c>, <c>GeographicArea</c>) are required and non-blank.
    /// </summary>
    public class CreateItineraryDTO : IValidatableObject
    {
        [Required(AllowEmptyStrings = false, ErrorMessage = "Title is required.")]
        [MaxLength(200, ErrorMessage = "Title cannot exceed 200 characters.")]
        public string Title { get; set; } = string.Empty;

        [Required(AllowEmptyStrings = false, ErrorMessage = "Description is required.")]
        [MaxLength(2000, ErrorMessage = "Description cannot exceed 2000 characters.")]
        public string Description { get; set; } = string.Empty;

        [Required(AllowEmptyStrings = false, ErrorMessage = "Theme is required.")]
        [MaxLength(200, ErrorMessage = "Theme cannot exceed 200 characters.")]
        public string Theme { get; set; } = string.Empty;

        [Required(AllowEmptyStrings = false, ErrorMessage = "Geographic area is required.")]
        [MaxLength(200, ErrorMessage = "Geographic area cannot exceed 200 characters.")]
        public string GeographicArea { get; set; } = string.Empty;

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (string.IsNullOrWhiteSpace(Title))
                yield return new ValidationResult("Title cannot be blank.", new[] { nameof(Title) });

            if (string.IsNullOrWhiteSpace(Description))
                yield return new ValidationResult("Description cannot be blank.", new[] { nameof(Description) });

            if (string.IsNullOrWhiteSpace(Theme))
                yield return new ValidationResult("Theme cannot be blank.", new[] { nameof(Theme) });

            if (string.IsNullOrWhiteSpace(GeographicArea))
                yield return new ValidationResult("Geographic area cannot be blank.", new[] { nameof(GeographicArea) });
        }
    }
}
