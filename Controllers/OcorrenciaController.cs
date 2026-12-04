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

        private async Task<Usuario?> ObterUsuario(int? usuarioId)
        {
            if (!usuarioId.HasValue) return null;
            return await _context.Usuarios.FindAsync(usuarioId.Value);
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
        public async Task<IActionResult> GetOcorrencias([FromQuery] int? usuarioId)
        {
            var usuario = await ObterUsuario(usuarioId);
            if (usuario == null)
                return Unauthorized("Usuário inválido.");

            var query = QueryOcorrenciasCompletas();

            if (usuario.Perfil == "Montador")
            {
                query = query.Where(oc =>
                    oc.MontadorId == usuario.MontadorId ||
                    (oc.Obra != null && oc.Obra.MontadorId == usuario.MontadorId));
            }

            return Ok(await query.ToListAsync());
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetOcorrencia(int id, [FromQuery] int? usuarioId)
        {
            var usuario = await ObterUsuario(usuarioId);
            if (usuario == null)
                return Unauthorized("Usuário inválido.");

            var ocorrencia = await _context.Ocorrencias
                .Include(oc => oc.Obra)
                    .ThenInclude(o => o.Cliente)
                .FirstOrDefaultAsync(oc => oc.Id == id);

            if (ocorrencia == null)
                return NotFound("Ocorrência não encontrada.");

            if (usuario.Perfil == "Montador" &&
                ocorrencia.MontadorId != usuario.MontadorId &&
                ocorrencia.Obra?.MontadorId != usuario.MontadorId)
            {
                return StatusCode(403, "Você não tem permissão para visualizar esta ocorrência.");
            }

            return Ok(new
            {
                ocorrencia.Id,
                ocorrencia.ObraId,
                ClienteNome = ocorrencia.Obra?.Cliente?.Nome,
                Endereco = ocorrencia.Obra?.Cliente?.Endereco,
                ocorrencia.FotoOcorrencia,
                ocorrencia.Local,
                ocorrencia.Descricao,
                ocorrencia.Prazo,
                ocorrencia.Resolvida
            });
        }

        [HttpGet("obra/{obraId:int}")]
        public async Task<IActionResult> GetPorObra(int obraId, [FromQuery] int? usuarioId)
        {
            var usuario = await ObterUsuario(usuarioId);
            if (usuario == null)
                return Unauthorized("Usuário inválido.");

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
        public async Task<IActionResult> Criar(CriarOcorrenciaDto dto, [FromQuery] int usuarioId)
        {
            var usuario = await ObterUsuario(usuarioId);
            if (usuario == null)
                return Unauthorized("Usuário inválido.");

            var obra = await _context.Obras.FirstOrDefaultAsync(o => o.Id == dto.ObraId);
            if (obra == null)
                return NotFound("Obra não encontrada.");

            if (usuario.Perfil == "Montador" && obra.MontadorId != usuario.MontadorId)
                return StatusCode(403, "Você só pode relatar ocorrências nas suas próprias obras.");

            int montadorIdFinal = usuario.Perfil == "Montador" && usuario.MontadorId.HasValue
                ? usuario.MontadorId.Value
                : (dto.MontadorId > 0 ? dto.MontadorId : obra.MontadorId);

            bool montadorExiste = await _context.Montadores.AnyAsync(m => m.Id == montadorIdFinal);
            if (!montadorExiste)
            {
                if (await _context.Montadores.AnyAsync(m => m.Id == obra.MontadorId))
                {
                    montadorIdFinal = obra.MontadorId;
                }
                else
                {
                    var primeiroMontador = await _context.Montadores.FirstOrDefaultAsync();
                    if (primeiroMontador == null)
                        return BadRequest("Nenhum montador cadastrado no sistema para vincular à ocorrência.");

                    montadorIdFinal = primeiroMontador.Id;
                }
            }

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

            obra.Status = "Com Ocorrência";

            _context.Ocorrencias.Add(ocorrencia);
            await _context.SaveChangesAsync();

            var ocorrenciaCompleta = await QueryOcorrenciasCompletas()
                .FirstOrDefaultAsync(o => o.Id == ocorrencia.Id);

            return CreatedAtAction(
                nameof(GetOcorrencia),
                new { id = ocorrencia.Id, usuarioId },
                ocorrenciaCompleta);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Atualizar(int id, CriarOcorrenciaDto dto, [FromQuery] int usuarioId)
        {
            var usuario = await ObterUsuario(usuarioId);
            if (usuario == null)
                return Unauthorized("Usuário inválido.");

            var ocorrencia = await _context.Ocorrencias
                .Include(o => o.Obra)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (ocorrencia == null)
                return NotFound("Ocorrência não encontrada.");

            if (usuario.Perfil == "Montador")
            {
                if (ocorrencia.MontadorId != usuario.MontadorId && ocorrencia.Obra?.MontadorId != usuario.MontadorId)
                    return StatusCode(403, "Você não tem permissão para editar esta ocorrência.");

                if (ocorrencia.Resolvida)
                    return StatusCode(403, "Não é possível editar uma ocorrência já solucionada.");
            }

            ocorrencia.Descricao = dto.Descricao;
            ocorrencia.FotoOcorrencia = dto.FotoOcorrencia;
            ocorrencia.Local = dto.Local;
            ocorrencia.Prazo = dto.Prazo;

            await _context.SaveChangesAsync();

            var ocorrenciaCompleta = await QueryOcorrenciasCompletas()
                .FirstOrDefaultAsync(o => o.Id == id);

            return Ok(ocorrenciaCompleta);
        }

        [HttpPatch("{id}/solucionar")]
        public async Task<IActionResult> Solucionar(int id, [FromQuery] int usuarioId)
        {
            var usuario = await ObterUsuario(usuarioId);
            if (usuario == null)
                return Unauthorized("Usuário inválido.");

            var ocorrencia = await _context.Ocorrencias
                .Include(o => o.Obra)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (ocorrencia == null)
                return NotFound("Ocorrência não encontrada.");

            if (usuario.Perfil == "Montador" &&
                ocorrencia.MontadorId != usuario.MontadorId &&
                ocorrencia.Obra?.MontadorId != usuario.MontadorId)
            {
                return StatusCode(403, "Você só pode solucionar ocorrências das suas próprias obras.");
            }

            ocorrencia.Resolvida = true;

            if (ocorrencia.Obra != null)
            {
                var temOutrasAbertas = await _context.Ocorrencias
                    .AnyAsync(o => o.ObraId == ocorrencia.ObraId && o.Id != id && !o.Resolvida);

                if (!temOutrasAbertas)
                    ocorrencia.Obra.Status = "Em Andamento";
            }

            await _context.SaveChangesAsync();

            return Ok(ocorrencia);
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Deletar(int id, [FromQuery] int usuarioId)
        {
            var usuario = await ObterUsuario(usuarioId);
            if (usuario == null || usuario.Perfil != "Escritorio")
                return StatusCode(403, "Apenas usuários do escritório podem excluir ocorrências.");

            var ocorrencia = await _context.Ocorrencias.FindAsync(id);
            if (ocorrencia == null)
                return NotFound("Ocorrência não encontrada.");

            _context.Ocorrencias.Remove(ocorrencia);
            await _context.SaveChangesAsync();

            return Ok("Ocorrência removida com sucesso.");
        }
    }
}