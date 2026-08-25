using Faturamento.EstoqueGrpc;
using Grpc.Net.Client;
using Grpc.Core;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;

namespace Faturamento.Services;

public class EstoqueGrpcClient
{
    private readonly EstoqueService.EstoqueServiceClient _client;
    private readonly ResiliencePipeline _pipeline;

    public EstoqueGrpcClient(IConfiguration configuration)
    {
        string endereco = configuration["EstoqueService:Endereco"]!;
        var channel = GrpcChannel.ForAddress(endereco);
        _client = new EstoqueService.EstoqueServiceClient(channel);

        _pipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                ShouldHandle = new PredicateBuilder().Handle<RpcException>(),
                MaxRetryAttempts = 3,
                Delay = TimeSpan.FromMilliseconds(200),
                BackoffType = DelayBackoffType.Exponential
            })
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions
            {
                ShouldHandle = new PredicateBuilder().Handle<RpcException>(),
                FailureRatio = 0.5,
                MinimumThroughput = 4,
                BreakDuration = TimeSpan.FromSeconds(15)
            })
            .Build();
    }

    public async Task<ProdutoResponse> ObterProdutoAsync(string codigo)
    {
        return await _pipeline.ExecuteAsync(async cancellationToken =>
        {
            var request = new ObterProdutoRequest { Codigo = codigo };
            return await _client.ObterProdutoAsync(request, cancellationToken: cancellationToken);
        });
    }

    public async Task<DebitarSaldoResponse> DebitarSaldoAsync(string codigo, int quantidade, bool simularFalha = false)
    {
        return await _pipeline.ExecuteAsync(async cancellationToken =>
        {
            var request = new DebitarSaldoRequest
            {
                Codigo = codigo,
                Quantidade = quantidade,
                SimularFalha = simularFalha
            };
            return await _client.DebitarSaldoAsync(request, cancellationToken: cancellationToken);
        });
    }
}