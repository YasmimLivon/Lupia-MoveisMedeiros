using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoveisMedeiros.Data;
using MoveisMedeiros.Models;
using MoveisMedeiros.Models.DTOs;

namespace MoveisMedeiros.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ResolucaoOcorrenciaController : ControllerBase
    {
        private readonly AppDbContext _context;

        public ResolucaoOcorrenciaController(AppDbContext context)
        {
            _context = context;
        }

        private async Task<bool> MontadorValido(int montadorId)
        {
            return await _context.Montadores.AnyAsync(m => m.Id == montadorId);
        }

        private static bool EstaConcluida(string? status)
        {
            if (string.IsNullOrWhiteSpace(status))
                return false;

            var statusLimpo = status.Trim();
            return statusLimpo.Equals("Resolvida", StringComparison.OrdinalIgnoreCase) ||
                   statusLimpo.Equals("Resolvido", StringComparison.OrdinalIgnoreCase) ||
                   statusLimpo.Equals("Concluída", StringComparison.OrdinalIgnoreCase) ||
                   statusLimpo.Equals("Concluida", StringComparison.OrdinalIgnoreCase) ||
                   statusLimpo.Equals("Concluído", StringComparison.OrdinalIgnoreCase) ||
                   statusLimpo.Equals("Concluido", StringComparison.OrdinalIgnoreCase);
        }

        private IQueryable<ResolucaoOcorrencia> QueryResolucoesCompletas()
        {
            return _context.ResolucaoOcorrencias
                .Include(r => r.Montador)
                .Include(r => r.Ocorrencia)
                    .ThenInclude(oc => oc.Montador)
                .Include(r => r.Ocorrencia)
                    .ThenInclude(oc => oc.Obra)
                        .ThenInclude(o => o.Cliente)
                .Include(r => r.Ocorrencia)
                    .ThenInclude(oc => oc.Obra)
                        .ThenInclude(o => o.Montador)
                .Include(r => r.Ocorrencia)
                    .ThenInclude(oc => oc.Obra)
                        .ThenInclude(o => o.Arquiteto);
        }

        [HttpGet]
        public async Task<IActionResult> GetResolucoes([FromQuery] int montadorId)
        {
            if (!await MontadorValido(montadorId))
                return StatusCode(403, "Acesso negado. Apenas montadores podem acessar resoluções de ocorrências.");

            var resolucoes = await QueryResolucoesCompletas().ToListAsync();

            return Ok(resolucoes);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetResolucao(int id, [FromQuery] int montadorId)
        {
            if (!await MontadorValido(montadorId))
                return StatusCode(403, "Acesso negado. Apenas montadores podem visualizar resoluções de ocorrências.");

            var resolucao = await QueryResolucoesCompletas()
                .FirstOrDefaultAsync(r => r.Id == id);

            if (resolucao == null)
                return NotFound("Resolução não encontrada.");

            return Ok(resolucao);
        }

        [HttpGet("ocorrencia/{ocorrenciaId:int}")]
        public async Task<IActionResult> GetPorOcorrencia(int ocorrenciaId, [FromQuery] int montadorId)
        {
            if (!await MontadorValido(montadorId))
                return StatusCode(403, "Acesso negado. Apenas montadores podem visualizar resoluções de ocorrências.");

            var resolucao = await QueryResolucoesCompletas()
                .FirstOrDefaultAsync(r => r.OcorrenciaId == ocorrenciaId);

            if (resolucao == null)
                return NotFound("Nenhuma resolução registrada para esta ocorrência.");

            return Ok(resolucao);
        }

        [HttpPost]
        public async Task<IActionResult> Criar(CriarResolucaoOcorrenciaDto dto)
        {
            if (!await MontadorValido(dto.MontadorId))
                return BadRequest("Montador não encontrado.");

            var ocorrencia = await _context.Ocorrencias.FindAsync(dto.OcorrenciaId);
            if (ocorrencia == null)
                return NotFound("Ocorrência não encontrada.");

            var resolucao = new ResolucaoOcorrencia
            {
                OcorrenciaId = dto.OcorrenciaId,
                AcaoTomada = dto.AcaoTomada,
                MontadorId = dto.MontadorId,
                PrazoResolucao = dto.PrazoResolucao,
                Status = dto.Status,
                DataResolucao = dto.DataResolucao,
                FotoResolucao = dto.FotoResolucao
            };

            ocorrencia.Resolvida = EstaConcluida(dto.Status);

            _context.ResolucaoOcorrencias.Add(resolucao);
            await _context.SaveChangesAsync();

            var resolucaoCompleta = await QueryResolucoesCompletas()
                .FirstOrDefaultAsync(r => r.Id == resolucao.Id);

            return CreatedAtAction(
                nameof(GetResolucao),
                new { id = resolucao.Id, montadorId = dto.MontadorId },
                resolucaoCompleta);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Atualizar(int id, CriarResolucaoOcorrenciaDto dto)
        {
            if (!await MontadorValido(dto.MontadorId))
                return StatusCode(403, "Acesso negado. Apenas montadores podem editar resoluções de ocorrências.");

            var resolucao = await _context.ResolucaoOcorrencias
                .Include(r => r.Ocorrencia)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (resolucao == null)
                return NotFound("Resolução não encontrada.");

            resolucao.AcaoTomada = dto.AcaoTomada;
            resolucao.MontadorId = dto.MontadorId;
            resolucao.PrazoResolucao = dto.PrazoResolucao;
            resolucao.Status = dto.Status;
            resolucao.DataResolucao = dto.DataResolucao;
            resolucao.FotoResolucao = dto.FotoResolucao;

            if (resolucao.Ocorrencia != null)
                resolucao.Ocorrencia.Resolvida = EstaConcluida(dto.Status);

            await _context.SaveChangesAsync();

            var resolucaoCompleta = await QueryResolucoesCompletas()
                .FirstOrDefaultAsync(r => r.Id == id);

            return Ok(resolucaoCompleta);
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Deletar(int id, [FromQuery] int montadorId)
        {
            if (!await MontadorValido(montadorId))
                return StatusCode(403, "Acesso negado. Apenas montadores podem excluir resoluções de ocorrências.");

            var resolucao = await _context.ResolucaoOcorrencias
                .Include(r => r.Ocorrencia)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (resolucao == null)
                return NotFound("Resolução não encontrada.");

            if (resolucao.Ocorrencia != null)
                resolucao.Ocorrencia.Resolvida = false;

            _context.ResolucaoOcorrencias.Remove(resolucao);
            await _context.SaveChangesAsync();

            return Ok("Resolução removida e ocorrência reaberta com sucesso.");
        }
    }
}