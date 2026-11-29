using ApiProjetos.Services.Projects;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace ApiProjetos.Controllers
{
    [ApiController]
    [Route("projects")]
    public class ProjectController : ControllerBase
    {
        private const string WriteRulesDescription =
            "startDate obrigatório e endDate opcional (null = em andamento), no formato AAAA-MM-DD com precisão de mês " +
            "(o dia é gravado como 01); nenhuma data pode ser posterior ao mês atual e endDate não pode ser anterior a startDate. " +
            "aiUsage obrigatório: none, assisted ou generated (sem diferenciar maiúsculas; gravado em minúsculas).";

        private readonly ProjectService _projectService;

        public ProjectController(ProjectService projectService)
        {
            _projectService = projectService;
        }

        [HttpGet]
        [SwaggerOperation(Summary = "GET", Description = "Listar todos os projetos, com startDate, endDate e aiUsage")]
        [SwaggerResponse(StatusCodes.Status200OK, "Lista de projetos", typeof(List<ProjectOutputDto>))]
        public async Task<IActionResult> GetAll()
        {
            var result = await _projectService.GetAll();
            return Ok(result);
        }

        [HttpGet("{id}")]
        [SwaggerOperation(Summary = "GET by ID", Description = "Obter projeto pelo ID, com startDate, endDate e aiUsage")]
        [SwaggerResponse(StatusCodes.Status200OK, "Projeto encontrado", typeof(ProjectOutputDto))]
        [SwaggerResponse(StatusCodes.Status404NotFound, "Projeto não encontrado")]
        public async Task<IActionResult> GetById(int id)
        {
            var project = await _projectService.GetById(id);
            if (project == null) return NotFound(new { message = "Projeto não encontrado" });
            return Ok(project);
        }

        [HttpPost]
        [SwaggerOperation(Summary = "POST", Description = "Criar novo projeto. " + WriteRulesDescription)]
        [SwaggerResponse(StatusCodes.Status201Created, "Projeto criado; corpo { \"id\": n }")]
        [SwaggerResponse(StatusCodes.Status400BadRequest, "Dados inválidos; corpo { \"message\": \"…\" } em português")]
        public async Task<IActionResult> Insert([FromBody] ProjectInputDto input)
        {
            var result = await _projectService.Insert(input);
            if (!result.Succeeded) return BadRequest(new { message = result.ErrorMessage });
            return CreatedAtAction(nameof(GetById), new { id = result.Id }, new { id = result.Id });
        }

        [HttpPut("{id}")]
        [SwaggerOperation(Summary = "PUT", Description = "Atualizar projeto existente. " + WriteRulesDescription)]
        [SwaggerResponse(StatusCodes.Status200OK, "Projeto atualizado; corpo { \"success\": true }")]
        [SwaggerResponse(StatusCodes.Status400BadRequest, "Dados inválidos; corpo { \"message\": \"…\" } em português")]
        [SwaggerResponse(StatusCodes.Status404NotFound, "Projeto não encontrado")]
        public async Task<IActionResult> Update(int id, [FromBody] ProjectInputDto input)
        {
            var result = await _projectService.Update(id, input);
            if (result.NotFound) return NotFound(new { message = "Projeto não encontrado para atualizar" });
            if (!result.Succeeded) return BadRequest(new { message = result.ErrorMessage });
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
