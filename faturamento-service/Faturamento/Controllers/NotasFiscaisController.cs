using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Faturamento.Data;
using Faturamento.Models;
using Faturamento.Services;
using Grpc.Core;
using Polly.CircuitBreaker;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Faturamento.Controllers;

public class CriarNotaFiscalRequest
{
    public List<ItemRequest> Itens { get; set; } = new();
}

public class ItemRequest
{
    public string CodigoProduto { get; set; } = string.Empty;
    public int Quantidade { get; set; }
}

[ApiController]
[Route("api/notas")]
public class NotasFiscaisController : ControllerBase
{
    private readonly FaturamentoDbContext _context;
    private readonly EstoqueGrpcClient _estoqueClient;

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public NotasFiscaisController(FaturamentoDbContext context, EstoqueGrpcClient estoqueClient)
    {
        _context = context;
        _estoqueClient = estoqueClient;
    }

    

    [HttpPost]
    public async Task<IActionResult> CriarNota([FromBody] CriarNotaFiscalRequest request)
    {
        if (request.Itens == null || request.Itens.Count == 0)
        {
            return BadRequest(new { erro = "a nota precisa ter ao menos um item" });
        }

        double CalcularMediana(List<double> valores)
        {
            var ordenados = valores.OrderBy(v => v).ToList();
            int meio = ordenados.Count / 2;

            if (ordenados.Count % 2 == 0)
            {
                return (ordenados[meio - 1] + ordenados[meio]) / 2.0;
            }

            return ordenados[meio];
        }

        async Task<object?> DetectarAnomalia(string codigoProduto, int quantidadeNova)
        {
            var quantidadesHistoricas = await _context.ItensNotaFiscal
                .Where(i => i.CodigoProduto == codigoProduto)
                .Select(i => (double)i.Quantidade)
                .ToListAsync();

            if (quantidadesHistoricas.Count < 3)
            {
                return null;
            }

            double mediana = CalcularMediana(quantidadesHistoricas);

            var desviosAbsolutos = quantidadesHistoricas
                .Select(q => Math.Abs(q - mediana))
                .ToList();
            double mad = CalcularMediana(desviosAbsolutos);

            if (mad == 0)
            {
                return null;
            }

            double zScoreModificado = 0.6745 * (quantidadeNova - mediana) / mad;

            if (Math.Abs(zScoreModificado) > 3.5)
            {
                return new
                {
                    codigoProduto,
                    quantidadeSolicitada = quantidadeNova,
                    medianaHistorica = mediana,
                    zScoreModificado = Math.Round(zScoreModificado, 2),
                    mensagem = "quantidade fora do padrão histórico para este produto"
                };
            }

            return null;
        }

        var alertasAnomalia = new List<object>();
        foreach (var item in request.Itens)
        {
            var alerta = await DetectarAnomalia(item.CodigoProduto, item.Quantidade);
            if (alerta != null)
            {
                alertasAnomalia.Add(alerta);
            }
        }

        int proximoNumero = (await _context.NotasFiscais
            .Select(n => (int?)n.Numero)
            .MaxAsync() ?? 0) + 1;

        var nota = new NotaFiscal
        {
            Numero = proximoNumero,
            Status = StatusNotaFiscal.Aberta,
            Itens = request.Itens.Select(i => new ItemNotaFiscal
            {
                CodigoProduto = i.CodigoProduto,
                Quantidade = i.Quantidade
            }).ToList()
        };

        _context.NotasFiscais.Add(nota);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(ObterNota), new { id = nota.Id }, new
        {
            nota,
            alertasAnomalia = alertasAnomalia.Count > 0 ? alertasAnomalia : null
        });
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> ObterNota(int id)
    {
        var nota = await _context.NotasFiscais
            .Include(n => n.Itens)
            .FirstOrDefaultAsync(n => n.Id == id);

        if (nota == null)
        {
            return NotFound(new { erro = "nota não encontrada" });
        }

        return Ok(nota);
    }

    [HttpGet]
    public async Task<IActionResult> ListarNotas()
    {
        var notas = await _context.NotasFiscais
            .Include(n => n.Itens)
            .OrderByDescending(n => n.Numero)
            .ToListAsync();

        return Ok(notas);
    }

    [HttpPost("{id}/imprimir")]
    public async Task<IActionResult> ImprimirNota(int id, [FromQuery] bool simularFalha = false)
    {
        Request.Headers.TryGetValue("Idempotency-Key", out var idempotencyKeyValues);
        string? idempotencyKey = idempotencyKeyValues.FirstOrDefault();

        async Task<IActionResult> ResponderERegistrar(int statusCode, object corpo)
        {
            if (!string.IsNullOrEmpty(idempotencyKey))
            {
                _context.IdempotencyKeys.Add(new IdempotencyKey
                {
                    Chave = idempotencyKey,
                    StatusCodeResposta = statusCode,
                    CorpoRespostaJson = JsonSerializer.Serialize(corpo, _jsonOptions)
                });
                await _context.SaveChangesAsync();
            }

            return StatusCode(statusCode, corpo);
        }

        if (!string.IsNullOrEmpty(idempotencyKey))
        {
            var chaveExistente = await _context.IdempotencyKeys
                .FirstOrDefaultAsync(k => k.Chave == idempotencyKey);

            if (chaveExistente != null)
            {
                var corpoSalvo = JsonSerializer.Deserialize<object>(chaveExistente.CorpoRespostaJson, _jsonOptions);
                return StatusCode(chaveExistente.StatusCodeResposta, corpoSalvo!);
            }
        }

        var nota = await _context.NotasFiscais
            .Include(n => n.Itens)
            .FirstOrDefaultAsync(n => n.Id == id);

        if (nota == null)
        {
            return await ResponderERegistrar(404, new { erro = "nota não encontrada" });
        }

        if (nota.Status != StatusNotaFiscal.Aberta)
        {
            return await ResponderERegistrar(400, new { erro = $"nota não pode ser impressa, status atual: {nota.Status}" });
        }

        try
        {
            var itensSemSaldo = new List<string>();
            foreach (var item in nota.Itens)
            {
                var produto = await _estoqueClient.ObterProdutoAsync(item.CodigoProduto);
                if (produto.Saldo < item.Quantidade)
                {
                    itensSemSaldo.Add(item.CodigoProduto);
                }
            }

            if (itensSemSaldo.Count > 0)
            {
                return await ResponderERegistrar(409, new
                {
                    erro = "saldo insuficiente para um ou mais itens",
                    itens = itensSemSaldo
                });
            }

            var itensComFalha = new List<object>();
            var itensDebitados = new List<string>();

            foreach (var item in nota.Itens)
            {
                var resultado = await _estoqueClient.DebitarSaldoAsync(item.CodigoProduto, item.Quantidade, simularFalha);

                if (!resultado.Sucesso)
                {
                    itensComFalha.Add(new { codigo = item.CodigoProduto, motivo = resultado.Mensagem });
                }
                else
                {
                    itensDebitados.Add(item.CodigoProduto);
                }
            }

            if (itensComFalha.Count > 0)
            {
                return await ResponderERegistrar(500, new
                {
                    erro = "falha ao debitar um ou mais itens durante a impressão",
                    itensDebitadosComSucesso = itensDebitados,
                    itensComFalha = itensComFalha,
                    aviso = "os itens acima já foram debitados no estoque; a nota NÃO foi fechada. Requer conciliação manual."
                });
            }

            nota.Status = StatusNotaFiscal.Fechada;
            await _context.SaveChangesAsync();

            return await ResponderERegistrar(200, nota);
        }
        catch (BrokenCircuitException)
        {
            return await ResponderERegistrar(503, new
            {
                erro = "o serviço de estoque está temporariamente indisponível (muitas falhas recentes). Tente novamente em alguns instantes.",
                notaPermaneceAberta = true
            });
        }
        catch (RpcException ex)
        {
            return await ResponderERegistrar(503, new
            {
                erro = "não foi possível se comunicar com o serviço de estoque",
                detalhe = ex.Status.Detail,
                notaPermaneceAberta = true
            });
        }
    }
}