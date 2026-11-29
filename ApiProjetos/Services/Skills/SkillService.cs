using ApiProjetos.Domains.Entities;
using Microsoft.EntityFrameworkCore;

namespace ApiProjetos.Services.Skills
{
    public class SkillService
    {
        private readonly PostgreDBSettings _postgreDBSettings;
        public SkillService(PostgreDBSettings postgreDBSettings)
        {
            _postgreDBSettings = postgreDBSettings;
        }
        public async Task<List<SkillOutputDto>> GetAll()
        {
            try
            {   
                var skills =  await _postgreDBSettings.Skills.ToListAsync();
                List<SkillOutputDto> outputDto = skills.Select(skill => new SkillOutputDto(skill)).ToList();
                return outputDto;
            }
            catch (Exception) {
                throw;
            }
        }

        public async Task<SkillOutputDto?> GetById(int id)
        {
            try
            {
                var skill = await _postgreDBSettings.Skills.FindAsync(id);
                if (skill == null) return null;

                return new SkillOutputDto(skill);
            }
            catch (Exception)
            {
                throw;
            }
        }

        public async Task<int> Insert(SkillInputDto input)
        {
            try
            {
                var entity = input.ToSkill();
                _postgreDBSettings.Skills.Add(entity);
                await _postgreDBSettings.SaveChangesAsync();
                return entity.Id;
            }
            catch (Exception ex)
            {
                throw new Exception("Erro ao salvar skill: " + ex.InnerException?.Message ?? ex.Message, ex);
            }
        }

        public async Task<bool> Update(int id, SkillInputDto input)
        {
            try
            {
                var existing = await _postgreDBSettings.Skills.FindAsync(id);
                if (existing == null) return false;

                input.Update(existing);
                _postgreDBSettings.Skills.Update(existing);
                await _postgreDBSettings.SaveChangesAsync();
                return true;
            }
            catch (Exception)
            {
                throw;
            }
        }

        public async Task<bool> Delete(int id)
        {
            try
            {
                var existing = await _postgreDBSettings.Skills.FindAsync(id);
                if (existing == null) return false;

                _postgreDBSettings.Skills.Remove(existing);
                await _postgreDBSettings.SaveChangesAsync();
                return true;
            }
            catch (Exception)
            {
                throw;
            }
        }
    }
}
