using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using ApiProjetos.Domains.Entities;
using Microsoft.EntityFrameworkCore;

namespace ApiProjetos.Services.Experiences
{
    public class ExperienceService
    {
        public const int MaxTextLength = 150;
        public const int MaxActivityLength = 500;
        public const int MaxActivities = 15;

        private const string DateFormat = "yyyy-MM-dd";

        private readonly PostgreDBSettings _postgreDBSettings;
        private readonly TimeProvider _timeProvider;

        public ExperienceService(PostgreDBSettings postgreDBSettings, TimeProvider timeProvider)
        {
            _postgreDBSettings = postgreDBSettings;
            _timeProvider = timeProvider;
        }

        public async Task<List<ExperienceOutputDto>> GetAll()
        {
            var experiences = await ExperiencesForRead().OrderBy(e => e.Id).ToListAsync();
            return experiences.Select(e => new ExperienceOutputDto(e)).ToList();
        }

        public async Task<ExperienceOutputDto?> GetById(int id)
        {
            var experience = await ExperiencesForRead().OrderBy(e => e.Id).FirstOrDefaultAsync(e => e.Id == id);
            return experience != null ? new ExperienceOutputDto(experience) : null;
        }

        public async Task<ExperienceWriteResult> Insert(ExperienceInputDto input)
        {
            if (!TryRead(input, out var draft, out var errorMessage))
                return ExperienceWriteResult.Invalid(errorMessage);

            var experience = new Experience();
            draft.ApplyFieldsTo(experience);
            AddActivities(experience, draft.Activities ?? new());

            var skills = await LoadSkills(input.SkillIds ?? new());
            for (var position = 0; position < skills.Count; position++)
                experience.ExperienceSkills.Add(ToLink(skills[position], position));

            _postgreDBSettings.Experiences.Add(experience);
            await _postgreDBSettings.SaveChangesAsync();
            return ExperienceWriteResult.Success(experience.Id);
        }

        public async Task<ExperienceWriteResult> Update(int id, ExperienceInputDto input)
        {
            if (!TryRead(input, out var draft, out var errorMessage))
                return ExperienceWriteResult.Invalid(errorMessage);

            var experience = await _postgreDBSettings.Experiences
                .Include(e => e.Activities)
                .Include(e => e.ExperienceSkills)
                .AsSplitQuery()
                .FirstOrDefaultAsync(e => e.Id == id);

            if (experience == null) return ExperienceWriteResult.Missing();

            draft.ApplyFieldsTo(experience);

            if (draft.Activities != null)
            {
                _postgreDBSettings.ExperienceActivities.RemoveRange(experience.Activities);
                experience.Activities.Clear();
                AddActivities(experience, draft.Activities);
            }

            if (input.SkillIds != null)
                ReconcileSkills(experience, await LoadSkills(input.SkillIds));

            await _postgreDBSettings.SaveChangesAsync();
            return ExperienceWriteResult.Success(experience.Id);
        }

        public async Task<bool> Delete(int id)
        {
            var experience = await _postgreDBSettings.Experiences
                .Include(e => e.Activities)
                .Include(e => e.ExperienceSkills)
                .AsSplitQuery()
                .FirstOrDefaultAsync(e => e.Id == id);

            if (experience == null) return false;

            _postgreDBSettings.Experiences.Remove(experience);
            await _postgreDBSettings.SaveChangesAsync();
            return true;
        }

        private IQueryable<Experience> ExperiencesForRead() =>
            _postgreDBSettings.Experiences
                .AsNoTracking()
                .Include(e => e.Activities)
                .Include(e => e.ExperienceSkills)
                    .ThenInclude(es => es.Skill)
                .AsSplitQuery();

        // Ids repetidos valem uma vez (primeira ocorrência); ids inexistentes são ignorados.
        private async Task<List<Skill>> LoadSkills(List<int> skillIds)
        {
            var ids = skillIds.Distinct().ToList();
            var existing = await _postgreDBSettings.Skills
                .Where(s => ids.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id);

            return ids.Where(existing.ContainsKey).Select(skillId => existing[skillId]).ToList();
        }

        private static ExperienceSkill ToLink(Skill skill, int position) =>
            new() { Skill = skill, SkillId = skill.Id, Position = position };

        // Atualiza a posição dos vínculos mantidos, remove os retirados e adiciona os novos: recriar um
        // vínculo com a mesma chave composta no mesmo contexto geraria conflito de rastreamento.
        private void ReconcileSkills(Experience experience, List<Skill> wanted)
        {
            var wantedIds = wanted.Select(s => s.Id).ToHashSet();

            foreach (var link in experience.ExperienceSkills.Where(l => !wantedIds.Contains(l.SkillId)).ToList())
            {
                experience.ExperienceSkills.Remove(link);
                _postgreDBSettings.ExperienceSkills.Remove(link);
            }

            for (var position = 0; position < wanted.Count; position++)
            {
                var skill = wanted[position];
                var link = experience.ExperienceSkills.FirstOrDefault(l => l.SkillId == skill.Id);
                if (link != null) link.Position = position;
                else experience.ExperienceSkills.Add(ToLink(skill, position));
            }
        }

        private static void AddActivities(Experience experience, List<ActivityDraft> activities)
        {
            for (var position = 0; position < activities.Count; position++)
            {
                experience.Activities.Add(new ExperienceActivity
                {
                    Position = position,
                    Description = activities[position].Description,
                    DescriptionBr = activities[position].DescriptionBr
                });
            }
        }

        private bool TryRead(
            ExperienceInputDto input,
            [NotNullWhen(true)] out ExperienceDraft? draft,
            [NotNullWhen(false)] out string? errorMessage)
        {
            draft = null;

            var company = Normalize(input.Company);
            var companyBr = Normalize(input.CompanyBr);
            var role = Normalize(input.Role);
            var roleBr = Normalize(input.RoleBr);
            var location = Normalize(input.Location);
            var locationBr = Normalize(input.LocationBr);

            errorMessage = RequiredText("company", company)
                ?? OptionalText("companyBr", companyBr)
                ?? RequiredText("role", role)
                ?? RequiredText("roleBr", roleBr)
                ?? OptionalText("location", location)
                ?? OptionalText("locationBr", locationBr);
            if (errorMessage != null) return false;

            errorMessage = ValidatePeriod(input, out var startDate, out var endDate);
            if (errorMessage != null) return false;

            errorMessage = ReadActivities(input.Activities, out var activities);
            if (errorMessage != null) return false;

            draft = new ExperienceDraft(
                company!, companyBr, role!, roleBr!, location, locationBr, startDate, endDate, activities);
            return true;
        }

        private static string? RequiredText(string field, string? value) =>
            value == null ? $"O campo {field} é obrigatório." : OptionalText(field, value);

        private static string? OptionalText(string field, string? value) =>
            value?.Length > MaxTextLength
                ? $"O campo {field} deve ter no máximo {MaxTextLength} caracteres."
                : null;

        private static string? ReadActivities(
            List<ExperienceActivityInputDto?>? input, out List<ActivityDraft>? activities)
        {
            activities = null;
            if (input == null) return null;

            if (input.Count > MaxActivities)
                return $"A experiência pode ter no máximo {MaxActivities} atividades.";

            var drafts = new List<ActivityDraft>();
            for (var index = 0; index < input.Count; index++)
            {
                var number = index + 1;
                var description = Normalize(input[index]?.Description);
                var descriptionBr = Normalize(input[index]?.DescriptionBr);

                if (description == null)
                    return $"A atividade {number} precisa do campo description.";
                if (descriptionBr == null)
                    return $"A atividade {number} precisa do campo descriptionBr.";
                if (description.Length > MaxActivityLength)
                    return $"O campo description da atividade {number} deve ter no máximo {MaxActivityLength} caracteres.";
                if (descriptionBr.Length > MaxActivityLength)
                    return $"O campo descriptionBr da atividade {number} deve ter no máximo {MaxActivityLength} caracteres.";

                drafts.Add(new ActivityDraft(description, descriptionBr));
            }

            activities = drafts;
            return null;
        }

        private string? ValidatePeriod(ExperienceInputDto input, out DateOnly startDate, out DateOnly? endDate)
        {
            startDate = default;
            endDate = null;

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

            return null;
        }

        private static string? Normalize(string? value)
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

        private sealed record ActivityDraft(string Description, string DescriptionBr);

        private sealed record ExperienceDraft(
            string Company,
            string? CompanyBr,
            string Role,
            string RoleBr,
            string? Location,
            string? LocationBr,
            DateOnly StartDate,
            DateOnly? EndDate,
            List<ActivityDraft>? Activities)
        {
            public void ApplyFieldsTo(Experience experience)
            {
                experience.Company = Company;
                experience.CompanyBr = CompanyBr;
                experience.Role = Role;
                experience.RoleBr = RoleBr;
                experience.Location = Location;
                experience.LocationBr = LocationBr;
                experience.StartDate = StartDate;
                experience.EndDate = EndDate;
            }
        }
    }
}
