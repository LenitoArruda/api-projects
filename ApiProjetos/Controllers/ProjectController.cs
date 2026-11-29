using ApiProjetos.Services.Projects;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace ApiProjetos.Controllers
{
    [ApiController]
    [Route("projects")]
    public class ProjectController : ControllerBase
    {
        private readonly ProjectService _projectService;

        public ProjectController(ProjectService projectService)
        {
            _projectService = projectService;
        }

        [HttpGet]
        [SwaggerOperation(Summary = "GET", Description = "Listar todos os projetos")]
        public async Task<IActionResult> GetAll()
        {
            var result = await _projectService.GetAll();
            return Ok(result);
        }

        [HttpGet("{id}")]
        [SwaggerOperation(Summary = "GET by ID", Description = "Obter projeto pelo ID")]
        public async Task<IActionResult> GetById(int id)
        {
            var project = await _projectService.GetById(id);
            if (project == null) return NotFound(new { message = "Projeto não encontrado" });
            return Ok(project);
        }

        [HttpPost]
        [SwaggerOperation(Summary = "POST", Description = "Criar novo projeto")]
        public async Task<IActionResult> Insert([FromBody] ProjectInputDto input)
        {
            var id = await _projectService.Insert(input);
            return CreatedAtAction(nameof(GetById), new { id }, new { id });
        }

        [HttpPut("{id}")]
        [SwaggerOperation(Summary = "PUT", Description = "Atualizar projeto existente")]
        public async Task<IActionResult> Update(int id, [FromBody] ProjectInputDto input)
        {
            var success = await _projectService.Update(id, input);
            if (!success) return NotFound(new { message = "Projeto não encontrado para atualizar" });
            return Ok(new { success = true });
        }

        [HttpDelete("{id}")]
        [SwaggerOperation(Summary = "DELETE", Description = "Deletar projeto existente")]
        public async Task<IActionResult> Delete(int id)
        {
            var success = await _projectService.Delete(id);
            if (!success) return NotFound(new { message = "Projeto não encontrado para deletar" });
            return Ok(new { success = true });
        }
    }
}
