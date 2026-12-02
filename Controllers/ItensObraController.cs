using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoveisMedeiros.Data;
using MoveisMedeiros.Models;
using MoveisMedeiros.Models.DTOs;

namespace MoveisMedeiros.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ItensObraController : ControllerBase 
    {
        private readonly AppDbContext _context;

        public ItensObraController(AppDbContext context)
        {
            _context = context;
        }
      

        [HttpGet("obra/{obraId:int}")]
        public async Task<IActionResult> GetPorObra(int obraId)
        {
            var resultado = await _context.Obras
                .Where(o => o.Id == obraId)
                .Select(o => new
                {
                    ObraId = o.Id,
                    o.Codigo,
                    o.Status,
                    o.Prazo,
                    o.PDF,
                    Cliente = o.Cliente == null ? null : new
                    {
                        o.Cliente.Nome,
                        o.Cliente.Telefone,
                        o.Cliente.Endereco
                    },
                    MontadorResponsavel = o.Montador != null ? o.Montador.Nome : null,
                    ResumoChecklist = new
                    {
                        Total = _context.ItensObras.Count(i => i.ObraId == o.Id),
                        Concluidos = _context.ItensObras.Count(i => i.ObraId == o.Id && i.Status == "Concluído")
                    },
                    Itens = _context.ItensObras
                        .Where(i => i.ObraId == o.Id)
                        .Select(i => new
                        {
                            i.Id,
                            i.NomeItem,
                            i.Status,
                            i.Descricao,
                            i.Foto,
                            i.Largura,
                            i.Altura,
                            i.Cor,
                            i.Local
                        })
                        .ToList()
                })
                .FirstOrDefaultAsync();

            if (resultado == null)
                return NotFound("Obra não encontrada.");

            return Ok(resultado);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetItem(int id)
        {
            var item = await _context.ItensObras
            .Include(i => i.Obra)
            .ThenInclude(o => o.Cliente)
            .Include(i => i.Obra)
            .ThenInclude(o => o.Montador)
            .Include(i => i.Obra)
            .ThenInclude(o => o.Arquiteto)
            .FirstOrDefaultAsync(i => i.Id == id);

            if (item == null)
                return NotFound("Item da obra não encontrado.");

            return Ok(item);
        }

        [HttpPost]
        public async Task<IActionResult> Criar(CriarItemObra dto)
        {
            var obraExiste = await _context.Obras.AnyAsync(o => o.Id == dto.ObraId);
            if (!obraExiste)
                return BadRequest("Obra não encontrada.");

            var item = new ItensObra
            {
                ObraId = dto.ObraId,
                NomeItem = dto.NomeItem,
                Largura = dto.Largura,
                Altura = dto.Altura,
                Cor = dto.Cor,
                Local = dto.Local,
                Status = dto.Status,
                Descricao = dto.Descricao,
                Foto = dto.Foto
            };

            _context.ItensObras.Add(item);
            await _context.SaveChangesAsync();

            var itemCompleto = await _context.ItensObras
                .Include(i => i.Obra)
                    .ThenInclude(o => o.Cliente)
                .Include(i => i.Obra)
                    .ThenInclude(o => o.Montador)
                .Include(i => i.Obra)
                    .ThenInclude(o => o.Arquiteto)
                .FirstOrDefaultAsync(i => i.Id == item.Id);

            return Ok(itemCompleto);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Atualizar(int id, CriarItemObra dto)
        {
            var item = await _context.ItensObras.FindAsync(id);
            if (item == null)
                return NotFound("Item da obra não encontrado.");

            item.ObraId = dto.ObraId;
            item.NomeItem = dto.NomeItem;
            item.Largura = dto.Largura;
            item.Altura = dto.Altura;
            item.Cor = dto.Cor;
            item.Local = dto.Local;
            item.Status = dto.Status;
            item.Descricao = dto.Descricao;
            item.Foto = dto.Foto;

            _context.ItensObras.Add(item);
            await _context.SaveChangesAsync();

            var itemCompleto = await _context.ItensObras
                .Include(i => i.Obra)
                    .ThenInclude(o => o.Cliente)
                .Include(i => i.Obra)
                    .ThenInclude(o => o.Montador)
                .Include(i => i.Obra)
                    .ThenInclude(o => o.Arquiteto)
                .FirstOrDefaultAsync(i => i.Id == item.Id);

            return Ok(itemCompleto);
        }

        [HttpPatch("{id}/status")]
        public async Task<IActionResult> AtualizarStatus(int id, [FromBody] string novoStatus)
        {
            var item = await _context.ItensObras
            .Include(i => i.Obra)
            .ThenInclude(o => o.Cliente)
            .Include(i => i.Obra)
            .ThenInclude(o => o.Montador)
            .Include(i => i.Obra)
            .ThenInclude(o => o.Arquiteto)
            .FirstOrDefaultAsync(i => i.Id == id);

            if (item == null)
                return NotFound("Item da obra não encontrado.");

            item.Status = novoStatus;
            await _context.SaveChangesAsync();

            return Ok(item);
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Deletar(int id)
        {
            var item = await _context.ItensObras.FindAsync(id);
            if (item == null)
                return NotFound("Item da obra não encontrado.");

            _context.ItensObras.Remove(item);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}