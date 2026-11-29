using ApiProjetos.Domains.Entities;
using ApiProjetos.Services.Skills;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace ApiProjetos.Controllers
{
    [ApiController]
    [Route("skills")]
    public class SkillController : ControllerBase
    {
        private readonly SkillService _skillService;

        public SkillController(SkillService skillService)
        {
            _skillService = skillService;
        }

        [HttpGet]
        [SwaggerOperation(Summary = "GET", Description = "Obter todas as skills")]
        public async Task<IActionResult> GetAll()
        {
            try
            {
                var outputDto = await _skillService.GetAll();
                return Ok(outputDto);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Erro interno no servidor", details = ex.Message });
            }
        }

        [HttpGet("{id}")]
        [SwaggerOperation(Summary = "GET by ID", Description = "Obter skill pelo ID")]
        public async Task<IActionResult> GetById(int id)
        {
            try
            {
                var skill = await _skillService.GetById(id);
                if (skill == null)
                    return NotFound(new { message = "Skill não encontrada" });

                return Ok(skill);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Erro interno no servidor", details = ex.Message });
            }
        }

        [HttpPost]
        [SwaggerOperation(Summary = "POST", Description = "Cadastrar nova skill")]
        public async Task<IActionResult> Insert([FromBody] SkillInputDto input)
        {
            try
            {
                var id = await _skillService.Insert(input);
                return CreatedAtAction(nameof(GetById), new { id }, new { id });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Erro ao inserir skill", details = ex.Message });
            }
        }

        [HttpPut("{id}")]
        [SwaggerOperation(Summary = "PUT", Description = "Atualizar uma skill existente")]
        public async Task<IActionResult> Update(int id, [FromBody] SkillInputDto input)
        {
            try
            {
                var success = await _skillService.Update(id, input);
                if (!success)
                    return NotFound(new { message = "Skill não encontrada para atualizar" });

                return Ok(new { success = true });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Erro ao atualizar skill", details = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        [SwaggerOperation(Summary = "DELETE", Description = "Deletar uma skill existente")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var success = await _skillService.Delete(id);
                if (!success)
                    return NotFound(new { message = "Skill não encontrada para deletar" });

                return Ok(new { success = true });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Erro ao deletar skill", details = ex.Message });
            }
        }
    }
}
