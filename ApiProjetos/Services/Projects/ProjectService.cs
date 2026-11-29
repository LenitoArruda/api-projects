using ApiProjetos.Domains.Entities;
using Microsoft.EntityFrameworkCore;

namespace ApiProjetos.Services.Projects
{
    public class ProjectService
    {
        private readonly PostgreDBSettings _postgreDBSettings;

        public ProjectService(PostgreDBSettings postgreDBSettings)
        {
            _postgreDBSettings = postgreDBSettings;
        }

        public async Task<int> Insert(ProjectInputDto input)
        {
            var entity = await input.ToProject(_postgreDBSettings);
            _postgreDBSettings.Projects.Add(entity);
            await _postgreDBSettings.SaveChangesAsync();
            return entity.Id;
        }

        public async Task<bool> Update(int id, ProjectInputDto input)
        {
            var project = await _postgreDBSettings.Projects
                .Include(p => p.Skills)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (project == null) return false;

            await input.Update(project, _postgreDBSettings);
            _postgreDBSettings.Projects.Update(project);
            await _postgreDBSettings.SaveChangesAsync();
            return true;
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
    }
}
