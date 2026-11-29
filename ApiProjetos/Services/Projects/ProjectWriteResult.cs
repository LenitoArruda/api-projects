namespace ApiProjetos.Services.Projects
{
    public sealed class ProjectWriteResult
    {
        private ProjectWriteResult(int? id, string? errorMessage, bool notFound)
        {
            Id = id;
            ErrorMessage = errorMessage;
            NotFound = notFound;
        }

        public int? Id { get; }
        public string? ErrorMessage { get; }
        public bool NotFound { get; }
        public bool Succeeded => ErrorMessage == null && !NotFound;

        public static ProjectWriteResult Success(int id) => new(id, null, false);
        public static ProjectWriteResult Invalid(string errorMessage) => new(null, errorMessage, false);
        public static ProjectWriteResult Missing() => new(null, null, true);
    }
}
