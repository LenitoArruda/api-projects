using ApiProjetos.Services.Experiences;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace ApiProjetos.Controllers
{
    [ApiController]
    [Route("experiences")]
    public class ExperienceController : ControllerBase
    {
        private const string WriteRulesDescription =
            "company, role e roleBr obrigatórios (até 150 caracteres; companyBr, location e locationBr opcionais). " +
            "startDate obrigatório e endDate opcional (null = cargo atual), no formato AAAA-MM-DD com precisão de mês " +
            "(o dia é gravado como 01); nenhuma data pode ser posterior ao mês atual e endDate não pode ser anterior a startDate. " +
            "activities (até 15; cada uma com description e descriptionBr de até 500 caracteres) e skillIds mantêm a ordem enviada; " +
            "no PUT, ausentes mantêm o que está gravado e [] remove tudo; skillIds inexistentes são ignorados.";

        private readonly ExperienceService _experienceService;

        public ExperienceController(ExperienceService experienceService)
        {
            _experienceService = experienceService;
        }

        [HttpGet]
        [SwaggerOperation(Summary = "GET", Description = "Listar todas as experiências profissionais, com atividades e skills")]
        [SwaggerResponse(StatusCodes.Status200OK, "Lista de experiências (vazia quando não há nenhuma)", typeof(List<ExperienceOutputDto>))]
        public async Task<IActionResult> GetAll()
        {
            var result = await _experienceService.GetAll();
            return Ok(result);
        }

        [HttpGet("{id}")]
        [SwaggerOperation(Summary = "GET by ID", Description = "Obter experiência pelo ID, com atividades e skills")]
        [SwaggerResponse(StatusCodes.Status200OK, "Experiência encontrada", typeof(ExperienceOutputDto))]
        [SwaggerResponse(StatusCodes.Status404NotFound, "Experiência não encontrada")]
        public async Task<IActionResult> GetById(int id)
        {
            var experience = await _experienceService.GetById(id);
            if (experience == null) return NotFound(new { message = "Experiência não encontrada" });
            return Ok(experience);
        }

        [HttpPost]
        [SwaggerOperation(Summary = "POST", Description = "Criar nova experiência. " + WriteRulesDescription)]
        [SwaggerResponse(StatusCodes.Status201Created, "Experiência criada; corpo { \"id\": n }")]
        [SwaggerResponse(StatusCodes.Status400BadRequest, "Dados inválidos; corpo { \"message\": \"…\" } em português")]
        public async Task<IActionResult> Insert([FromBody] ExperienceInputDto input)
        {
            var result = await _experienceService.Insert(input);
            if (!result.Succeeded) return BadRequest(new { message = result.ErrorMessage });
            return CreatedAtAction(nameof(GetById), new { id = result.Id }, new { id = result.Id });
        }

        [HttpPut("{id}")]
        [SwaggerOperation(Summary = "PUT", Description = "Atualizar experiência existente. " + WriteRulesDescription)]
        [SwaggerResponse(StatusCodes.Status200OK, "Experiência atualizada; corpo { \"success\": true }")]
        [SwaggerResponse(StatusCodes.Status400BadRequest, "Dados inválidos; corpo { \"message\": \"…\" } em português")]
        [SwaggerResponse(StatusCodes.Status404NotFound, "Experiência não encontrada")]
        public async Task<IActionResult> Update(int id, [FromBody] ExperienceInputDto input)
        {
            var result = await _experienceService.Update(id, input);
            if (result.NotFound) return NotFound(new { message = "Experiência não encontrada para atualizar" });
            if (!result.Succeeded) return BadRequest(new { message = result.ErrorMessage });
            return Ok(new { success = true });
        }

        [HttpDelete("{id}")]
        [SwaggerOperation(Summary = "DELETE", Description = "Deletar experiência existente, com suas atividades e vínculos de skills (as skills permanecem)")]
        [SwaggerResponse(StatusCodes.Status200OK, "Experiência removida; corpo { \"success\": true }")]
        [SwaggerResponse(StatusCodes.Status404NotFound, "Experiência não encontrada")]
        public async Task<IActionResult> Delete(int id)
        {
            var success = await _experienceService.Delete(id);
            if (!success) return NotFound(new { message = "Experiência não encontrada para deletar" });
            return Ok(new { success = true });
        }
    }
}
