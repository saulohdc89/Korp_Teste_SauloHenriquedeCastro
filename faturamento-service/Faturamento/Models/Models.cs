namespace Faturamento.Models;

using System.Text.Json.Serialization;

public enum StatusNotaFiscal
{
    Aberta,
    Fechada
}

public class NotaFiscal
{
    public int Id { get; set; }
    public int Numero { get; set; }
    public StatusNotaFiscal Status { get; set; } = StatusNotaFiscal.Aberta;
    public DateTime CriadaEm { get; set; } = DateTime.UtcNow;

    public List<ItemNotaFiscal> Itens { get; set; } = new();
}

public class ItemNotaFiscal
{
    public int Id { get; set; }
    public int NotaFiscalId { get; set; }

    [JsonIgnore]
    public NotaFiscal NotaFiscal { get; set; } = null!;

    public string CodigoProduto { get; set; } = string.Empty;
    public int Quantidade { get; set; }
}

public class IdempotencyKey
{
    public int Id { get; set; }
    public string Chave { get; set; } = string.Empty;
    public int StatusCodeResposta { get; set; }
    public string CorpoRespostaJson { get; set; } = string.Empty;
    public DateTime CriadaEm { get; set; } = DateTime.UtcNow;
}