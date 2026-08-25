# Korp_Teste_SauloHenriquedeCastro

Sistema de emissão de Notas Fiscais, desenvolvido como teste técnico para a KORP ERP.

## Arquitetura

O projeto é dividido em três partes independentes, comunicando-se entre si:

- **Serviço de Estoque** (Go) — controle de produtos e saldos
- **Serviço de Faturamento** (C# / .NET 10) — gestão de notas fiscais
- **Frontend** (Angular 22) — interface do usuário

```
┌─────────────┐      REST       ┌──────────────────┐      gRPC       ┌──────────────────┐
│   Angular   │ ───────────────▶│   Faturamento     │────────────────▶│     Estoque       │
│  (porta     │                 │   (C# .NET 10)    │                 │      (Go)         │
│   4200)     │◀─────────────── │   porta 5063      │◀────────────────│  REST: 8080       │
└─────────────┘      REST       └──────────────────┘                 │  gRPC: 50051      │
                                                                        └──────────────────┘
```

A comunicação entre os dois microsserviços (Faturamento → Estoque) é feita via **gRPC**, usando um contrato compartilhado (`proto/estoque.proto`). A comunicação do Angular com os dois backends é feita via **REST**.

## Como rodar

### Opção 1: Docker Compose (recomendado)

Pré-requisito: Docker + Docker Compose.

```bash
docker compose up --build
```

Acesse `http://localhost:4200`.

### Opção 2: rodando cada serviço manualmente

Pré-requisitos: Go 1.22+, .NET 10 SDK, Node 20+/Angular CLI 22.

```bash
# Terminal 1 — Estoque (Go)
cd estoque-service
go run .

# Terminal 2 — Faturamento (C#)
cd faturamento-service/Faturamento
dotnet run

# Terminal 3 — Frontend (Angular)
cd frontend/korp-frontend
ng serve
```

Acesse `http://localhost:4200`.

## Detalhamento técnico

### Angular

- **Ciclo de vida utilizado**: `ngOnInit`, para disparar o carregamento inicial de dados (produtos e notas) assim que cada tela é montada.
- **RxJS**: usado através do `HttpClient`, que retorna `Observable` em todas as chamadas HTTP. As respostas são consumidas via `.subscribe({ next, error })` nos componentes, atualizando o estado local (Signals) a partir dos dados recebidos.
- **Outras bibliotecas**: `@angular/forms` (Reactive Forms) para os formulários de cadastro de produto e criação de nota fiscal, com validação declarativa (`Validators.required`, `Validators.min`).
- **Componentes visuais**: nenhuma biblioteca de UI externa foi utilizada — os componentes são HTML nativo estilizado manualmente, priorizando simplicidade para o escopo do teste.
- **Gerenciamento de estado**: Signals (`signal()`, `.set()`, `.update()`) no lugar de Observables/BehaviorSubjects para o estado local dos componentes — abordagem recomendada nas versões recentes do Angular.
- **Decorator `@Service()`**: usado no lugar do tradicional `@Injectable({ providedIn: 'root' })`, recurso introduzido no Angular 22, combinado com a função `inject()` para injeção de dependências (em vez de injeção via construtor).
- **Novo control flow** (`@if`, `@for`, `@empty`) no lugar das diretivas estruturais antigas (`*ngIf`, `*ngFor`).

### Serviço de Estoque (Go)

- **Gerenciamento de dependências**: Go Modules (`go.mod`/`go.sum`).
- **Framework**: Gin, para os endpoints REST consumidos pelo Angular.
- **gRPC**: implementado com `google.golang.org/grpc`, expondo os métodos `ObterProduto` e `DebitarSaldo` para o serviço de Faturamento.
- **Persistência**: SQLite (`database/sql` + driver `go-sqlite3`).
- **Tratamento de concorrência** *(requisito opcional)*: lock otimista com coluna `version` na tabela de produtos. Toda operação de débito de saldo é condicionada a um `UPDATE ... WHERE version = ?`; se a linha já tiver sido alterada por outra requisição concorrente, o `UPDATE` afeta 0 linhas e a operação é reexecutada (até 5 tentativas, com pequeno intervalo entre elas). Isso resolve corretamente o cenário de duas notas disputando a última unidade de um produto.
- **Tratamento de falhas**: o endpoint gRPC `DebitarSaldo` aceita um campo `simular_falha`, usado para demonstrar de forma controlada o cenário de indisponibilidade do serviço (ver seção sobre o C#).

### Serviço de Faturamento (C# / .NET 10)

- **Framework**: ASP.NET Core Web API (Controllers).
- **Persistência**: Entity Framework Core + SQLite, com migrations.
- **LINQ**: utilizado extensivamente nas consultas — por exemplo, na numeração sequencial das notas (`_context.NotasFiscais.Select(n => (int?)n.Numero).MaxAsync()`), na listagem ordenada (`.OrderByDescending(...)`) e no carregamento de relacionamentos (`.Include(n => n.Itens)`).
- **Tratamento de erros e exceções**: blocos `try/catch` dedicados no endpoint de impressão de notas, capturando especificamente `BrokenCircuitException` (circuito aberto) e `RpcException` (falha de comunicação gRPC), traduzindo-as em respostas HTTP claras (503) em vez de expor stack traces ao cliente.
- **Tratamento de falhas** *(requisito obrigatório)*: implementado com **Polly** (`Polly.Core` 8.x), compondo um pipeline de resiliência com:
  - **Retry** com backoff exponencial (até 3 tentativas) para falhas transitórias na chamada gRPC ao serviço de Estoque;
  - **Circuit Breaker**, que abre o circuito após 50% de falhas em uma janela mínima de 4 chamadas, interrompendo novas tentativas por 15 segundos e evitando sobrecarregar um serviço já instável.
  - O cenário é demonstrável via o parâmetro `?simularFalha=true` no endpoint de impressão, que força o serviço de Estoque a retornar erro propositalmente.
- **Idempotência** *(requisito opcional)*: implementada via header `Idempotency-Key` no endpoint de impressão de notas. A primeira requisição com uma dada chave é processada normalmente e o resultado (código HTTP + corpo da resposta) é persistido; requisições subsequentes com a mesma chave retornam a resposta já registrada, sem reprocessar a operação — prevenindo efeitos colaterais duplicados em caso de reenvio de requisição (timeout, clique duplo, etc).
- **IA — Detecção de anomalias** *(requisito opcional)*: ao criar uma nova nota fiscal, cada item é analisado estatisticamente contra o histórico de quantidades já pedidas daquele produto, usando **z-score modificado** (mediana + MAD — Median Absolute Deviation) em vez de média/desvio padrão tradicional, por ser mais resistente a valores extremos (outliers) já presentes no próprio histórico. Quantidades com z-score modificado acima de 3.5 geram um alerta informativo na resposta da API, sem bloquear a criação da nota.
- **Arquitetura de microsserviços**: dois serviços independentes (Estoque e Faturamento), cada um com seu próprio banco de dados, comunicando-se via gRPC (contrato compartilhado em `proto/estoque.proto`).
- **CORS**: habilitado explicitamente para a origem do frontend Angular (`http://localhost:4200`).

### Requisitos opcionais implementados

- ✅ Tratamento de Concorrência (lock otimista, Go)
- ✅ Uso de Inteligência Artificial (detecção de anomalias, C#)
- ✅ Implementação de Idempotência (C#)

## Estrutura do repositório

```
├── proto/                   # Contrato gRPC compartilhado
├── estoque-service/          # Microsserviço de Estoque (Go)
├── faturamento-service/       # Microsserviço de Faturamento (C#)
└── frontend/korp-frontend/    # Aplicação Angular
```