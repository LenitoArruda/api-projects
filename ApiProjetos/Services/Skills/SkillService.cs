using System.Diagnostics.CodeAnalysis;
using ApiProjetos.Domains.Entities;
using Microsoft.EntityFrameworkCore;

namespace ApiProjetos.Services.Skills
{
    public class SkillService
    {
        public const int MaxCapabilities = 15;
        public const int MaxCapabilityLength = 150;

        private readonly PostgreDBSettings _postgreDBSettings;

        public SkillService(PostgreDBSettings postgreDBSettings)
        {
            _postgreDBSettings = postgreDBSettings;
        }

        public async Task<List<SkillWithProjectsOutputDto>> GetAll()
        {
            var skills = await SkillsWithProjects().ToListAsync();
            return skills.Select(skill => new SkillWithProjectsOutputDto(skill)).ToList();
        }

        public async Task<SkillWithProjectsOutputDto?> GetById(int id)
        {
            var skill = await SkillsWithProjects().FirstOrDefaultAsync(s => s.Id == id);
            return skill != null ? new SkillWithProjectsOutputDto(skill) : null;
        }

        public async Task<SkillWriteResult> Insert(SkillInputDto input)
        {
            if (!TryReadCapabilities(input, out var capabilities, out var errorMessage))
                return SkillWriteResult.Invalid(errorMessage);

            var entity = input.ToSkill(capabilities.En, capabilities.Br);
            _postgreDBSettings.Skills.Add(entity);
            await _postgreDBSettings.SaveChangesAsync();
            return SkillWriteResult.Success(entity.Id);
        }

        public async Task<SkillWriteResult> Update(int id, SkillInputDto input)
        {
            if (!TryReadCapabilities(input, out var capabilities, out var errorMessage))
                return SkillWriteResult.Invalid(errorMessage);

            var existing = await _postgreDBSettings.Skills.FindAsync(id);
            if (existing == null) return SkillWriteResult.Missing();

            input.Update(existing, capabilities.En, capabilities.Br);
            await _postgreDBSettings.SaveChangesAsync();
            return SkillWriteResult.Success(existing.Id);
        }

        public async Task<bool> Delete(int id)
        {
            var existing = await _postgreDBSettings.Skills.FindAsync(id);
            if (existing == null) return false;

            _postgreDBSettings.Skills.Remove(existing);
            await _postgreDBSettings.SaveChangesAsync();
            return true;
        }

        private IQueryable<Skill> SkillsWithProjects() =>
            _postgreDBSettings.Skills
                .AsNoTracking()
                .Include(s => s.ProjectSkills)
                .ThenInclude(ps => ps.Project);

        private static bool TryReadCapabilities(
            SkillInputDto input,
            [NotNullWhen(true)] out SkillCapabilities? capabilities,
            [NotNullWhen(false)] out string? errorMessage)
        {
            capabilities = null;

            errorMessage = NormalizeCapabilities(input.Capabilities, "capabilities", out var en);
            if (errorMessage != null) return false;

            errorMessage = NormalizeCapabilities(input.CapabilitiesBr, "capabilitiesBr", out var br);
            if (errorMessage != null) return false;

            capabilities = new SkillCapabilities(en, br);
            return true;
        }

        private static string? NormalizeCapabilities(List<string>? input, string field, out List<string> normalized)
        {
            normalized = new List<string>();
            if (input == null) return null;

            if (input.Count > MaxCapabilities)
                return $"O campo {field} aceita no máximo {MaxCapabilities} itens.";

            foreach (var item in input)
            {
                var capability = item?.Trim() ?? string.Empty;
                if (capability.Length == 0)
                    return $"O campo {field} não pode conter itens vazios.";

                if (capability.Length > MaxCapabilityLength)
                    return $"Cada item de {field} deve ter no máximo {MaxCapabilityLength} caracteres.";

                normalized.Add(capability);
            }

            return null;
        }

        private sealed record SkillCapabilities(List<string> En, List<string> Br);
    }
}
