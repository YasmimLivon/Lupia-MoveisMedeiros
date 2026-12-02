using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoveisMedeiros.Data;
using MoveisMedeiros.Models;
using MoveisMedeiros.Models.DTOs;

namespace MoveisMedeiros.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ObraController : ControllerBase
    {
        private readonly AppDbContext _context;

        public ObraController(AppDbContext context)
        {
            _context = context;
        }

       
        private async Task<Usuario?> ObterUsuario(int usuarioId)
        {
            return await _context.Usuarios.FindAsync(usuarioId);
        }

        [HttpGet]
        public async Task<IActionResult> GetObras([FromQuery] int usuarioId)
        {
            var usuario = await ObterUsuario(usuarioId);
            if (usuario == null) return Unauthorized("Usuário inválido.");

            var query = _context.Obras
                .Include(o => o.Cliente)
                .Include(o => o.Montador)
                .Include(o => o.Arquiteto)
                .AsQueryable();

            if (usuario.Perfil == "Montador")
                query = query.Where(o => o.MontadorId == usuario.MontadorId);

            return Ok(await query.ToListAsync());
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetObra(int id, [FromQuery] int usuarioId)
        {
            var usuario = await ObterUsuario(usuarioId);
            if (usuario == null) return Unauthorized("Usuário inválido.");

            var obra = await _context.Obras
                .Include(o => o.Cliente)
                .Include(o => o.Montador)
                .Include(o => o.Arquiteto)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (obra == null)
                return NotFound("Obra não encontrada.");

         
            if (usuario.Perfil == "Montador" && obra.MontadorId != usuario.MontadorId)
                return StatusCode(403, "Você não tem permissão para visualizar esta obra.");

            return Ok(obra);
        }

        [HttpGet("ativas")]
        public async Task<IActionResult> GetAtivas([FromQuery] int usuarioId)
        {
            var usuario = await ObterUsuario(usuarioId);
            if (usuario == null) return Unauthorized("Usuário inválido.");

            var query = _context.Obras
                .Include(o => o.Cliente)
                .Include(o => o.Montador)
                .Include(o => o.Arquiteto)
                .Where(o => o.Status != "Concluida");

            if (usuario.Perfil == "Montador")
                query = query.Where(o => o.MontadorId == usuario.MontadorId);

            return Ok(await query.ToListAsync());
        }

        [HttpGet("concluidas")]
        public async Task<IActionResult> GetConcluidas([FromQuery] int usuarioId)
        {
            var usuario = await ObterUsuario(usuarioId);
            if (usuario == null) return Unauthorized("Usuário inválido.");

            var query = _context.Obras
                .Include(o => o.Cliente)
                .Include(o => o.Montador)
                .Include(o => o.Arquiteto)
                .Where(o => o.Status == "Concluida");

            if (usuario.Perfil == "Montador")
                query = query.Where(o => o.MontadorId == usuario.MontadorId);

            return Ok(await query.ToListAsync());
        }

        [HttpPost]
        public async Task<IActionResult> Criar([FromQuery] int usuarioId, CriarObraDto dto)
        {
            var usuario = await ObterUsuario(usuarioId);
            if (usuario == null || usuario.Perfil != "Escritorio")
                return StatusCode(403, "Apenas usuários do escritório podem criar obras.");

            var arquiteto = await _context.Arquitetos.FindAsync(dto.ArquitetoId);
            if (arquiteto == null)
                return BadRequest("Arquiteto não encontrado.");

            var obra = new Obra
            {
                Codigo = dto.Codigo,
                ClienteId = dto.ClienteId,
                MontadorId = dto.MontadorId,
                ArquitetoId = dto.ArquitetoId,
                DataInspecao = dto.DataInspecao,
                Prazo = dto.Prazo,
                PDF = dto.PDF,
                Status = dto.Status
            };

            _context.Obras.Add(obra);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                obra.Id,
                obra.Codigo,
                obra.ClienteId,
                obra.MontadorId,
                obra.ArquitetoId,
                NomeArquiteto = arquiteto.Nome,
                obra.DataInspecao,
                obra.Prazo,
                obra.PDF,
                obra.Status
            });
        }

       
        [HttpPatch("{id}/concluir")]
        public async Task<IActionResult> ConcluirObra(int id, [FromQuery] int usuarioId)
        {
            var usuario = await _context.Usuarios.FindAsync(usuarioId);
            if (usuario == null)
                return Unauthorized("Usuário inválido.");

            var obra = await _context.Obras.FindAsync(id);
            if (obra == null)
                return NotFound("Obra não encontrada.");

         
            if (usuario.Perfil == "Montador" && obra.MontadorId != usuario.MontadorId)
                return StatusCode(403, "Você só pode concluir as suas próprias obras.");

            obra.Status = "Concluída";
            await _context.SaveChangesAsync();

            return Ok(obra);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Atualizar(int id, [FromQuery] int usuarioId, CriarObraDto dto)
        {
            var usuario = await ObterUsuario(usuarioId);
            if (usuario == null || usuario.Perfil != "Escritorio")
                return StatusCode(403, "Apenas usuários do escritório podem editar obras.");

            var obra = await _context.Obras.FindAsync(id);
            if (obra == null)
                return NotFound("Obra não encontrada.");

            obra.Codigo = dto.Codigo;
            obra.ClienteId = dto.ClienteId;
            obra.MontadorId = dto.MontadorId;
            obra.ArquitetoId = dto.ArquitetoId;
            obra.DataInspecao = dto.DataInspecao;
            obra.Prazo = dto.Prazo;
            obra.PDF = dto.PDF;
            obra.Status = dto.Status;

            await _context.SaveChangesAsync();
            return Ok(obra);
        }
    }
}