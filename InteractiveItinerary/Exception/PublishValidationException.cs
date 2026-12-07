namespace InteractiveItinerary.Exceptions
{
    /// <summary>
    /// Raised when an itinerary fails one or more publishing preconditions, carrying every shortcoming.
    /// </summary>
    public class PublishValidationException : InvalidOperationException
    {
        public IReadOnlyList<string> Errors { get; }

        public PublishValidationException(IReadOnlyList<string> errors)
            : base(string.Join(" ", errors))
        {
            Errors = errors;
        }
    }
}
