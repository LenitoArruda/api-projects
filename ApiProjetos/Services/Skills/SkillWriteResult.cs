namespace ApiProjetos.Services.Skills
{
    public sealed class SkillWriteResult
    {
        private SkillWriteResult(int? id, string? errorMessage, bool notFound)
        {
            Id = id;
            ErrorMessage = errorMessage;
            NotFound = notFound;
        }

        public int? Id { get; }
        public string? ErrorMessage { get; }
        public bool NotFound { get; }
        public bool Succeeded => ErrorMessage == null && !NotFound;

        public static SkillWriteResult Success(int id) => new(id, null, false);
        public static SkillWriteResult Invalid(string errorMessage) => new(null, errorMessage, false);
        public static SkillWriteResult Missing() => new(null, null, true);
    }
}
