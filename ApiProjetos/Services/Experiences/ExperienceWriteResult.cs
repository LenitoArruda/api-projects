namespace ApiProjetos.Services.Experiences
{
    public sealed class ExperienceWriteResult
    {
        private ExperienceWriteResult(int? id, string? errorMessage, bool notFound)
        {
            Id = id;
            ErrorMessage = errorMessage;
            NotFound = notFound;
        }

        public int? Id { get; }
        public string? ErrorMessage { get; }
        public bool NotFound { get; }
        public bool Succeeded => ErrorMessage == null && !NotFound;

        public static ExperienceWriteResult Success(int id) => new(id, null, false);
        public static ExperienceWriteResult Invalid(string errorMessage) => new(null, errorMessage, false);
        public static ExperienceWriteResult Missing() => new(null, null, true);
    }
}
