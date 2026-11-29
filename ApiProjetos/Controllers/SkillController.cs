using ApiProjetos.Services.Skills;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace ApiProjetos.Controllers
{
    [ApiController]
    [Route("skills")]
    public class SkillController : ControllerBase
    {
        private const string WriteRulesDescription =
            "capabilities (inglês) e capabilitiesBr (português) são opcionais (ausentes = listas vazias): " +
            "até 15 itens por idioma, cada um não vazio e com até 150 caracteres; a ordem é preservada.";

        private readonly SkillService _skillService;

        public SkillController(SkillService skillService)
        {
            _skillService = skillService;
        }

        [HttpGet]
        [SwaggerOperation(Summary = "GET", Description = "Obter todas as skills, com capacidades e projetos relacionados (com o uso da skill em cada projeto)")]
        [SwaggerResponse(StatusCodes.Status200OK, "Lista de skills", typeof(List<SkillWithProjectsOutputDto>))]
        public async Task<IActionResult> GetAll()
        {
            var outputDto = await _skillService.GetAll();
            return Ok(outputDto);
        }

        [HttpGet("{id}")]
        [SwaggerOperation(Summary = "GET by ID", Description = "Obter skill pelo ID, com capacidades e projetos relacionados (com o uso da skill em cada projeto)")]
        [SwaggerResponse(StatusCodes.Status200OK, "Skill encontrada", typeof(SkillWithProjectsOutputDto))]
        [SwaggerResponse(StatusCodes.Status404NotFound, "Skill não encontrada")]
        public async Task<IActionResult> GetById(int id)
        {
            var skill = await _skillService.GetById(id);
            if (skill == null) return NotFound(new { message = "Skill não encontrada" });
            return Ok(skill);
        }

        [HttpPost]
        [SwaggerOperation(Summary = "POST", Description = "Cadastrar nova skill. " + WriteRulesDescription)]
        [SwaggerResponse(StatusCodes.Status201Created, "Skill criada; corpo { \"id\": n }")]
        [SwaggerResponse(StatusCodes.Status400BadRequest, "Dados inválidos; corpo { \"message\": \"…\" } em português")]
        public async Task<IActionResult> Insert([FromBody] SkillInputDto input)
        {
            var result = await _skillService.Insert(input);
            if (!result.Succeeded) return BadRequest(new { message = result.ErrorMessage });
            return CreatedAtAction(nameof(GetById), new { id = result.Id }, new { id = result.Id });
        }

        [HttpPut("{id}")]
        [SwaggerOperation(Summary = "PUT", Description = "Atualizar uma skill existente. " + WriteRulesDescription)]
        [SwaggerResponse(StatusCodes.Status200OK, "Skill atualizada; corpo { \"success\": true }")]
        [SwaggerResponse(StatusCodes.Status400BadRequest, "Dados inválidos; corpo { \"message\": \"…\" } em português")]
        [SwaggerResponse(StatusCodes.Status404NotFound, "Skill não encontrada")]
        public async Task<IActionResult> Update(int id, [FromBody] SkillInputDto input)
        {
            var result = await _skillService.Update(id, input);
            if (result.NotFound) return NotFound(new { message = "Skill não encontrada para atualizar" });
            if (!result.Succeeded) return BadRequest(new { message = result.ErrorMessage });
            return Ok(new { success = true });
        }

        [HttpDelete("{id}")]
        [SwaggerOperation(Summary = "DELETE", Description = "Deletar uma skill existente")]
        public async Task<IActionResult> Delete(int id)
        {
            var success = await _skillService.Delete(id);
            if (!success) return NotFound(new { message = "Skill não encontrada para deletar" });
            return Ok(new { success = true });
        }
    }
}
