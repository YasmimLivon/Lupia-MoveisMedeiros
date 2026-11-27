using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoveisMedeiros.Data;
using MoveisMedeiros.Models;
using MoveisMedeiros.Models.DTOs;

namespace MoveisMedeiros.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class OcorrenciaController : ControllerBase
    {
        private readonly AppDbContext _context;

        public OcorrenciaController(AppDbContext context)
        {
            _context = context;
        }

        private async Task<bool> MontadorValido(int montadorId)
        {
            return await _context.Montadores.AnyAsync(m => m.Id == montadorId);
        }

        private async Task<bool> PodeVisualizar(int? montadorId, int? usuarioId)
        {
            if (montadorId.HasValue && await _context.Montadores.AnyAsync(m => m.Id == montadorId.Value))
                return true;

            if (usuarioId.HasValue && await _context.Usuarios.AnyAsync(u => u.Id == usuarioId.Value))
                return true;

            return false;
        }

        private IQueryable<Ocorrencia> QueryOcorrenciasCompletas()
        {
            return _context.Ocorrencias
                .Include(oc => oc.Montador)
                .Include(oc => oc.Obra)
                    .ThenInclude(o => o.Cliente)
                .Include(oc => oc.Obra)
                    .ThenInclude(o => o.Montador)
                .Include(oc => oc.Obra)
                    .ThenInclude(o => o.Arquiteto);
        }

        [HttpGet]
        public async Task<IActionResult> GetOcorrencias([FromQuery] int? montadorId, [FromQuery] int? usuarioId)
        {
            if (!await PodeVisualizar(montadorId, usuarioId))
                return StatusCode(403, "Acesso negado. Apenas montadores e usuários autorizados podem visualizar ocorrências.");

            var ocorrencias = await QueryOcorrenciasCompletas().ToListAsync();

            return Ok(ocorrencias);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetOcorrencia(int id, [FromQuery] int? montadorId, [FromQuery] int? usuarioId)
        {
            if (!await PodeVisualizar(montadorId, usuarioId))
                return StatusCode(403, "Acesso negado.");

            var ocorrencia = await _context.Ocorrencias
                .Where(oc => oc.Id == id)
                .Select(oc => new
                {
                    oc.Id,
                    oc.ObraId,
                    ClienteNome = oc.Obra != null && oc.Obra.Cliente != null ? oc.Obra.Cliente.Nome : null,
                    Endereco = oc.Obra != null && oc.Obra.Cliente != null ? oc.Obra.Cliente.Endereco : null,
                    oc.FotoOcorrencia,
                    oc.Local,
                    oc.Descricao,
                    oc.Prazo,
                    oc.Resolvida
                })
                .FirstOrDefaultAsync();

            if (ocorrencia == null)
                return NotFound("Ocorrência não encontrada.");

            return Ok(ocorrencia);
        }

        [HttpGet("obra/{obraId:int}")]
        public async Task<IActionResult> GetPorObra(int obraId, [FromQuery] int? montadorId, [FromQuery] int? usuarioId)
        {
            if (!await PodeVisualizar(montadorId, usuarioId))
                return StatusCode(403, "Acesso negado.");

            var ocorrencias = await _context.Ocorrencias
                .Where(oc => oc.ObraId == obraId)
                .Select(oc => new
                {
                    oc.Id,
                    oc.ObraId,
                    ClienteNome = oc.Obra != null && oc.Obra.Cliente != null ? oc.Obra.Cliente.Nome : null,
                    Endereco = oc.Obra != null && oc.Obra.Cliente != null ? oc.Obra.Cliente.Endereco : null,
                    oc.FotoOcorrencia,
                    oc.Local,
                    oc.Descricao,
                    oc.Prazo,
                    oc.Resolvida
                })
                .ToListAsync();

            return Ok(ocorrencias);
        }

        [HttpPost]
        public async Task<IActionResult> Criar(CriarOcorrenciaDto dto, [FromQuery] int? usuarioId)
        {
            var montadorEhValido = await MontadorValido(dto.MontadorId);
            var usuarioEhValido = usuarioId.HasValue && await _context.Usuarios.AnyAsync(u => u.Id == usuarioId.Value);

            if (!montadorEhValido && !usuarioEhValido)
                return StatusCode(403, "Acesso negado. Apenas montadores ou usuários autorizados podem registrar ocorrências.");

            var obra = await _context.Obras.FirstOrDefaultAsync(o => o.Id == dto.ObraId);
            if (obra == null)
                return NotFound("Obra não encontrada.");

            var montadorIdFinal = montadorEhValido ? dto.MontadorId : obra.MontadorId;

            var ocorrencia = new Ocorrencia
            {
                ObraId = dto.ObraId,
                MontadorId = montadorIdFinal,
                FotoOcorrencia = dto.FotoOcorrencia,
                Descricao = dto.Descricao,
                Local = dto.Local,
                Prazo = dto.Prazo,
                Resolvida = false
            };

            _context.Ocorrencias.Add(ocorrencia);
            await _context.SaveChangesAsync();

            var ocorrenciaCompleta = await QueryOcorrenciasCompletas()
                .FirstOrDefaultAsync(o => o.Id == ocorrencia.Id);

            return CreatedAtAction(
                nameof(GetOcorrencia),
                new { id = ocorrencia.Id, montadorId = montadorIdFinal },
                ocorrenciaCompleta);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Atualizar(int id, CriarOcorrenciaDto dto, [FromQuery] int? usuarioId)
        {
            var montadorEhValido = await MontadorValido(dto.MontadorId);
            var usuarioEhValido = usuarioId.HasValue && await _context.Usuarios.AnyAsync(u => u.Id == usuarioId.Value);

            if (!montadorEhValido && !usuarioEhValido)
                return StatusCode(403, "Acesso negado. Apenas montadores ou usuários autorizados podem editar ocorrências.");

            var ocorrencia = await _context.Ocorrencias.FindAsync(id);
            if (ocorrencia == null)
                return NotFound("Ocorrência não encontrada.");

            ocorrencia.ObraId = dto.ObraId;
            ocorrencia.MontadorId = montadorEhValido ? dto.MontadorId : ocorrencia.MontadorId;
            ocorrencia.Descricao = dto.Descricao;
            ocorrencia.FotoOcorrencia = dto.FotoOcorrencia;
            ocorrencia.Local = dto.Local;
            ocorrencia.Prazo = dto.Prazo;

            await _context.SaveChangesAsync();

            var ocorrenciaCompleta = await QueryOcorrenciasCompletas()
                .FirstOrDefaultAsync(o => o.Id == id);

            return Ok(ocorrenciaCompleta);
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Deletar(int id, [FromQuery] int? montadorId, [FromQuery] int? usuarioId)
        {
            if (!await PodeVisualizar(montadorId, usuarioId))
                return StatusCode(403, "Acesso negado. Apenas montadores e usuários autorizados podem visualizar ocorrências.");

            var ocorrencia = await _context.Ocorrencias.FindAsync(id);
            if (ocorrencia == null)
                return NotFound("Ocorrência não encontrada.");

            _context.Ocorrencias.Remove(ocorrencia);
            await _context.SaveChangesAsync();

            return Ok("Ocorrência removida com sucesso.");
        }
    }
}