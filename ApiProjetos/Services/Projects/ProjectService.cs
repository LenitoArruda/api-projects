using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using ApiProjetos.Domains.Entities;
using Microsoft.EntityFrameworkCore;

namespace ApiProjetos.Services.Projects
{
    public class ProjectService
    {
        public const int MaxSkillUsageLength = 500;

        private const string DateFormat = "yyyy-MM-dd";
        private static readonly string[] AllowedAiUsages = { "none", "assisted", "generated" };

        private readonly PostgreDBSettings _postgreDBSettings;
        private readonly TimeProvider _timeProvider;

        public ProjectService(PostgreDBSettings postgreDBSettings, TimeProvider timeProvider)
        {
            _postgreDBSettings = postgreDBSettings;
            _timeProvider = timeProvider;
        }

        public async Task<ProjectWriteResult> Insert(ProjectInputDto input)
        {
            if (!TryReadTimeline(input, out var timeline, out var errorMessage))
                return ProjectWriteResult.Invalid(errorMessage);

            var entity = await input.ToProject(_postgreDBSettings);
            timeline.ApplyTo(entity);
            _postgreDBSettings.Projects.Add(entity);
            await _postgreDBSettings.SaveChangesAsync();
            return ProjectWriteResult.Success(entity.Id);
        }

        public async Task<ProjectWriteResult> Update(int id, ProjectInputDto input)
        {
            if (!TryReadTimeline(input, out var timeline, out var errorMessage))
                return ProjectWriteResult.Invalid(errorMessage);

            var project = await _postgreDBSettings.Projects
                .Include(p => p.Skills)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (project == null) return ProjectWriteResult.Missing();

            await input.Update(project, _postgreDBSettings);
            timeline.ApplyTo(project);
            _postgreDBSettings.Projects.Update(project);
            await _postgreDBSettings.SaveChangesAsync();
            return ProjectWriteResult.Success(project.Id);
        }

        public async Task<ProjectWriteResult> UpdateSkillUsage(int projectId, int skillId, ProjectSkillUsageInputDto input)
        {
            var usage = NormalizeUsage(input.Usage);
            var usageBr = NormalizeUsage(input.UsageBr);

            if (usage?.Length > MaxSkillUsageLength)
                return ProjectWriteResult.Invalid($"O campo usage deve ter no máximo {MaxSkillUsageLength} caracteres.");

            if (usageBr?.Length > MaxSkillUsageLength)
                return ProjectWriteResult.Invalid($"O campo usageBr deve ter no máximo {MaxSkillUsageLength} caracteres.");

            var link = await _postgreDBSettings.ProjectSkills.FindAsync(projectId, skillId);
            if (link == null) return ProjectWriteResult.Missing();

            link.Usage = usage;
            link.UsageBr = usageBr;
            await _postgreDBSettings.SaveChangesAsync();
            return ProjectWriteResult.Success(projectId);
        }

        public async Task<ProjectOutputDto?> GetById(int id)
        {
            var project = await _postgreDBSettings.Projects
                .Include(p => p.Skills)
                .FirstOrDefaultAsync(p => p.Id == id);

            return project != null ? new ProjectOutputDto(project) : null;
        }

        public async Task<List<ProjectOutputDto>> GetAll()
        {
            var projects = await _postgreDBSettings.Projects
                .Include(p => p.Skills)
                .ToListAsync();

            return projects.Select(p => new ProjectOutputDto(p)).ToList();
        }


        public async Task<bool> Delete(int id)
        {
            var project = await _postgreDBSettings.Projects.FindAsync(id);
            if (project == null) return false;

            _postgreDBSettings.Projects.Remove(project);
            await _postgreDBSettings.SaveChangesAsync();
            return true;
        }

        private bool TryReadTimeline(
            ProjectInputDto input,
            [NotNullWhen(true)] out ProjectTimeline? timeline,
            [NotNullWhen(false)] out string? errorMessage)
        {
            timeline = null;
            errorMessage = ValidateTimeline(input, out var startDate, out var endDate, out var aiUsage);
            if (errorMessage != null) return false;

            timeline = new ProjectTimeline(startDate, endDate, aiUsage);
            return true;
        }

        private string? ValidateTimeline(
            ProjectInputDto input, out DateOnly startDate, out DateOnly? endDate, out string aiUsage)
        {
            startDate = default;
            endDate = null;
            aiUsage = input.AiUsage?.Trim().ToLowerInvariant() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(input.StartDate))
                return "O campo startDate é obrigatório.";

            if (!TryParseMonth(input.StartDate, out startDate))
                return "O campo startDate deve estar no formato AAAA-MM-DD.";

            if (!string.IsNullOrWhiteSpace(input.EndDate))
            {
                if (!TryParseMonth(input.EndDate, out var parsedEndDate))
                    return "O campo endDate deve estar no formato AAAA-MM-DD.";

                endDate = parsedEndDate;
            }

            var currentMonth = CurrentMonth();
            if (startDate > currentMonth)
                return "O campo startDate não pode ser posterior ao mês atual.";

            if (endDate > currentMonth)
                return "O campo endDate não pode ser posterior ao mês atual.";

            if (endDate < startDate)
                return "O campo endDate não pode ser anterior ao startDate.";

            if (aiUsage.Length == 0)
                return "O campo aiUsage é obrigatório.";

            if (!AllowedAiUsages.Contains(aiUsage))
                return "O campo aiUsage deve ser none, assisted ou generated.";

            return null;
        }

        private static string? NormalizeUsage(string? value)
        {
            var trimmed = value?.Trim();
            return string.IsNullOrEmpty(trimmed) ? null : trimmed;
        }

        private static bool TryParseMonth(string value, out DateOnly month)
        {
            if (!DateOnly.TryParseExact(value.Trim(), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                month = default;
                return false;
            }

            month = FirstDayOfMonth(date);
            return true;
        }

        private DateOnly CurrentMonth() =>
            FirstDayOfMonth(DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime));

        private static DateOnly FirstDayOfMonth(DateOnly date) => new(date.Year, date.Month, 1);

        private sealed record ProjectTimeline(DateOnly StartDate, DateOnly? EndDate, string AiUsage)
        {
            public void ApplyTo(Project project)
            {
                project.StartDate = StartDate;
                project.EndDate = EndDate;
                project.AiUsage = AiUsage;
            }
        }
    }
}
