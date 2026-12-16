namespace InteractiveItinerary.Exceptions
{
    /// <summary>
    /// Raised when an experience proposal fails one or more validation or eligibility rules,
    /// carrying every shortcoming so all errors can be returned at once.
    /// </summary>
    public class ExperienceValidationException : InvalidOperationException
    {
        public IReadOnlyList<string> Errors { get; }

        public ExperienceValidationException(IReadOnlyList<string> errors)
            : base(string.Join(" ", errors))
        {
            Errors = errors;
        }
    }
}
