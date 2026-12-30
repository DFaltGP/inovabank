# InovaBank

Aplicação de conta bancária PJ em .NET 10 + SvelteKit (Svelte 5) evoluída a partir de um teste técnico. O foco do repositório é tratar de forma explícita os problemas práticos de um ledger financeiro: concorrência em saldo, duplicidade de requisições, perda de eventos entre banco e fila, leitura desacoplada de escrita e upload/validação de documentos sem trafegar binários pela API.

---

## Visão geral da arquitetura

A API escreve no PostgreSQL dentro de transações ACID usando *Transactional Outbox* (MassTransit). O Worker consome os eventos publicados via SNS/SQS (LocalStack em dev), classifica transações com a Gemini API (com cache no Redis) e projeta os modelos de leitura (*Read Models*) no MongoDB.

```mermaid
flowchart LR
    UI["Frontend (SvelteKit / Svelte 5)\nlocalhost:5173"]
    API["InovaBank.Api (.NET 10)\nlocalhost:8080"]
    PG[("PostgreSQL 17\nWrite Model + Outbox")]
    RD[("Redis 7\nIdempotência + Cache")]
    S3["S3 (LocalStack)\ninovabank-documents"]
    SNS["SNS (LocalStack)\nTópicos de domínio"]
    SQS["SQS (LocalStack)\nFilas + _error"]
    WK["InovaBank.Worker (.NET 10)\nConsumers MassTransit"]
    MG[("MongoDB\nRead Model (Accounts / Statements)")]
    RWS["ReceitaWS\nConsulta CNPJ"]
    GEM["Gemini API\ngemini-3.5-flash-lite"]

    UI -- "REST JSON" --> API
    UI -- "PUT direto (Presigned URL)" --> S3
    API -- "EF Core + FOR UPDATE + Outbox" --> PG
    API -- "Lock idempotência / Cache CNPJ" --> RD
    API -- "Read queries (saldo/extrato/conta)" --> MG
    API -- "Presign / Exists / Download" --> S3
    API -- "GET v1/cnpj (Polly)" --> RWS
    API -- "Validação multimodal KYC (Polly)" --> GEM
    PG -. "Outbox delivery" .-> SNS
    SNS --> SQS
    SQS --> WK
    WK -- "Classificação categoria + cache" --> GEM
    WK -- "Cache categorias (7d)" --> RD
    WK -- "Projeção assíncrona (upsert)" --> MG
```

---

## Fluxos principais

### 1. Abertura de conta e validação de documento (KYC)

O arquivo não passa pelo body da API em `POST /api/v1/accounts`. O navegador sobe o PDF/JPG/PNG direto para o bucket via URL pré-assinada, pede a análise multimodal para a Gemini API e, por fim, envia apenas a chave (`fileKey`) para abertura da conta.

```mermaid
sequenceDiagram
    participant UI as SvelteKit (/onboarding)
    participant API as InovaBank.Api
    participant S3 as S3 (LocalStack)
    participant GEM as Gemini API
    participant RWS as ReceitaWS
    participant PG as PostgreSQL

    UI->>API: POST /api/v1/documents/upload-url
    API-->>UI: { uploadUrl (localhost:4566, HTTP), fileKey }
    UI->>S3: PUT uploadUrl (arquivo binário)
    S3-->>UI: 200 OK
    UI->>API: POST /api/v1/documents/validate (fileKey, cnpj, razaoSocial)
    API->>S3: DownloadAsync(fileKey)
    API->>GEM: generateContent (inline_data + prompt KYC)
    GEM-->>API: JSON { verdict, documentType, reasons, summary }
    API-->>UI: Approved | NeedsReview | Rejected
    UI->>API: POST /api/v1/accounts (cnpj, agencia, imagemDocumento)
    API->>RWS: GET /v1/cnpj/{cnpj} (cache Redis 24h)
    API->>S3: ExistsAsync(fileKey)
    API->>PG: INSERT Account + OutboxMessage (AccountCreatedEvent)
    API-->>UI: 201 Created (accountId)
```

> Caso `Gemini__ApiKey` não esteja configurada ou o serviço falhe, `GeminiDocumentValidationService` retorna um fallback explícito (`NeedsReview`) para análise manual em vez de derrubar o onboarding.

### 2. Movimentações (CQRS + idempotência + Outbox)

```mermaid
sequenceDiagram
    participant UI as SvelteKit (/transactions)
    participant API as InovaBank.Api
    participant RD as Redis
    participant PG as PostgreSQL (Write)
    participant BUS as SNS/SQS (LocalStack)
    participant WK as InovaBank.Worker
    participant MG as MongoDB (Read)

    UI->>API: POST /api/v1/accounts/{id}/deposit|withdraw|transfer (idempotencyKey)
    API->>RD: SETNX idempotency:{op}:{key} (TTL 2 min)
    alt chave já existente
        API-->>UI: 409 Conflict
    else lock adquirido
        API->>PG: BEGIN -> SELECT *, xmin FROM "Accounts" ... FOR UPDATE
        Note over API,PG: Em transferências, os 2 IDs são ordenados antes do lock para evitar deadlock
        API->>PG: Atualiza saldo + INSERT Transaction + OutboxMessage -> COMMIT
        API->>RD: SET idempotency:{op}:{key} (TTL 24h)
        API-->>UI: 204 No Content
    end
    PG-->>BUS: MassTransit Outbox entrega TransactionCreatedEvent / TransferCreatedEvent
    BUS-->>WK: Consume()
    WK->>MG: Upsert em Statements (idempotente por TransactionId + AccountId)
    WK->>MG: $inc Balance em Accounts (somente se inserido agora)
    UI->>API: GET /api/v1/accounts/{id}/balance (polling curto até refletir no Read Model)
```

---

## Onde cada tecnologia entra e qual problema resolve

- **.NET 10 (`InovaBank.Api` / `InovaBank.Worker`):** separa o processo HTTP de curta duração dos consumers assíncronos que atualizam o lado de leitura.
- **PostgreSQL 17 (EF Core):** fonte de verdade do ledger. Garante consistência ACID, constraint de saldo não negativo (`CK_Accounts_Balance_NonNegative`), lock pessimista (`FOR UPDATE`), concorrência otimista via `xmin` e persistência do Outbox do MassTransit.
- **MongoDB (`InovaBank_ReadModel`):** armazena `Accounts` e `Statements` já prontos para leitura de saldo, resumo da home e extrato paginado com filtros, evitando `JOIN`s nas consultas.
- **Redis 7:** cumpre dois papéis distintos: trava de idempotência (`SETNX` antes da transação + retenção de 24h após sucesso) e cache (respostas da ReceitaWS por 24h e classificação de categorias de transação por 7 dias).
- **MassTransit + Amazon SQS/SNS:** abstração de mensageria e entrega transacional via Outbox (`AddEntityFrameworkOutbox`), mantendo a publicação do evento atômica com a gravação no PostgreSQL.
- **Polly (`Microsoft.Extensions.Http.Polly`):** *retry* com backoff e *circuit breaker* nas chamadas HTTP externas para ReceitaWS (3 falhas → break de 15s) e Gemini API (3 falhas → break de 30s).
- **MediatR + FluentValidation:** pipeline `ValidationBehavior` antes dos handlers de Commands/Queries, padronizando validação de entrada e mapeamento `Result<T>` → HTTP em `ApiControllerBase`.
- **Gemini API (`gemini-3.5-flash-lite`):** análise multimodal do documento de abertura (KYC) e classificação automática de lançamentos no extrato em 8 categorias (`Alimentação`, `Transporte`, `Fornecedores`, `Serviços`, `Impostos`, `Salários`, `Transferências`, `Outros`).
- **SvelteKit / Svelte 5 (runes) + Tailwind CSS v4 + pnpm (`web/`):** interface web PJ com onboarding guiado em 4 etapas (`/onboarding`), dashboard (`/`) com ocultação de saldo, extrato filtrável (`/statement`), movimentações em 2 passos com revisão e `idempotencyKey` (`/transactions`) e configurações/encerramento de conta (`/settings`).

---

## Uso de AWS (via LocalStack em desenvolvimento)

Não há IaC (Terraform/CDK/CloudFormation) versionado neste repositório (`[confirmar no repo]` para provisionamento de produção). Em desenvolvimento local, todos os serviços AWS abaixo são emulados pelo **LocalStack** na porta `4566`:

| Serviço | Cenário real no repo | Problema que resolve | O que quebraria sem ele | Trade-off / Custo |
| --- | --- | --- | --- | --- |
| **Amazon S3** | Upload direto de PDF/JPG/PNG via URL pré-assinada (`S3FileStorageService`, bucket `inovabank-documents`) | Evita trafegar e segurar arquivos de até 10 MB em memória na API e desacopla armazenamento do container | A API teria que receber `multipart/form-data`, armazenar em disco local (perdido ao recriar container) e perderia compatibilidade com URLs temporárias | Exige configuração explícita de CORS no bucket e separação entre `LocalStack` (rede interna Docker) e `LocalStackPublic` (`localhost:4566` com `Protocol.HTTP`) para assinatura correta da URL |
| **Amazon SNS** | Publicação dos eventos de domínio pelo Outbox do MassTransit (`AccountCreatedEvent`, `AccountStatusChangedEvent`, `AccountClosedEvent`, `TransactionCreatedEvent`, `TransferCreatedEvent`) | Fan-out pub/sub: permite que novos consumidores assinem eventos de conta ou transação sem alterar quem publica | O produtor precisaria conhecer cada fila/consumidor diretamente, aumentando acoplamento | Um salto extra de rede e nomenclatura de tópicos gerada pelo MassTransit; em produção tem custo por milhão de publicações |
| **Amazon SQS** | Filas consumidas pelo `InovaBank.Worker` (`AccountCreated`, `TransactionCreated`, `TransferCreated`, etc.) e fila de erro (`*_error`) | Absorve picos, isola falhas de projeção/IA do caminho crítico da API e retém mensagens com erro para reprocessamento | Uma indisponibilidade no MongoDB, Redis ou Worker derrubaria ou travaria as requisições de depósito/saque | Consistência eventual (o saldo no MongoDB leva alguns milissegundos após o `204` do Postgres) e exige consumidores idempotentes + monitoramento de filas `*_error` |

---

## Evolução em relação ao teste técnico original

O repositório partiu de uma API bancária simples e foi evoluído em ciclos (PRs #1 a #5):

- **Idempotência e concorrência no ledger:** além da chave de idempotência no Redis (`SETNX` com liberação automática em caso de falha e promoção para 24h em sucesso), as operações de escrita usam `SELECT *, xmin FROM "Accounts" WHERE "Id" = @p0 FOR UPDATE` dentro de transação. Em transferências, os dois `Guid`s de conta são ordenados (`OrderBy`) antes do lock para evitar *deadlock* quando A→B e B→A ocorrem ao mesmo tempo.
- **Por que `xmin` importava:** em PostgreSQL, `xmin` é uma coluna de sistema oculta que `SELECT *` não retorna quando usada em subquery pelo EF Core. Incluí-la explicitamente corrigiu erros `500` (`42703: column i.xmin does not exist`) em depósitos, saques e transferências.
- **Projeção idempotente no Worker:** `TransactionCreatedConsumer` e `TransferCreatedConsumer` checam/fazem `upsert` em `Statements` com `$setOnInsert` e só executam `$inc` em `Balance` quando `UpsertedId != null`, evitando saldo duplicado em reentregas de fila.
- **Migração de mensageria e storage:** troca para SQS/SNS e S3 (via LocalStack), com `PutCORSConfigurationAsync` automático na inicialização da API e suporte a URL pública pré-assinada (`ConnectionStrings__LocalStackPublic`).
- **Camada de IA e frontend:** integração com Gemini (`gemini-3.5-flash-lite`) para pré-validação KYC e classificação de extrato, além da aplicação SvelteKit/Svelte 5 em `web/` cobrindo todos os fluxos.

---

## Estrutura do repositório

```text
.
├── InovaBank.Domain          # Entidades (Account, Transaction), VOs (Cnpj), eventos e interfaces
├── InovaBank.Application     # Commands, Queries, Validators (FluentValidation) e behaviors
├── InovaBank.Infrastructure  # EF Core (Postgres), MongoContext, Redis, S3, ReceitaWS, Gemini
├── InovaBank.Api             # Controllers REST, Swagger, CORS, GlobalExceptionHandler, HealthChecks
├── InovaBank.Worker          # Host de consumers MassTransit (projeção MongoDB + classificação IA)
├── InovaBank.UnitTests       # Testes unitários (domínio e serviços Gemini)
├── web                       # Frontend SvelteKit / Svelte 5 + Tailwind CSS v4 (pnpm)
├── docker-compose.yaml       # Postgres, MongoDB, Redis, LocalStack, API e Worker
└── Dockerfile                # Build multi-stage compartilhado por API e Worker
```

---

## Como rodar localmente

### Pré-requisitos

- Docker e Docker Compose
- Node.js 20+ e `pnpm` (para o frontend em `web/`)
- Token do LocalStack (`LOCALSTACK_AUTH_TOKEN`) — e opcionalmente uma chave `GEMINI_API_KEY` (sem ela, KYC cai em `NeedsReview` e classificação cai em `Outros`)

### 1. Variáveis de ambiente

Copie `.env-example` para `.env` na raiz e preencha os valores:

```bash
cp .env-example .env
```

```env
LOCALSTACK_AUTH_TOKEN=seu-token-localstack
GEMINI_API_KEY=sua-chave-gemini-opcional
```

### 2. Subir backend e infraestrutura

```bash
docker compose up -d --build
```

Na inicialização, a API aplica as migrations do PostgreSQL automaticamente, cria o bucket `inovabank-documents` no LocalStack e aplica a regra de CORS do S3.

Serviços expostos:
- **API Base:** `http://localhost:8080/api/v1`
- **Swagger UI:** `http://localhost:8080/swagger`
- **Health (live / ready):** `http://localhost:8080/health/live` e `http://localhost:8080/health/ready`
- **LocalStack (S3/SQS/SNS):** `http://localhost:4566`
- **PostgreSQL:** `localhost:5432` | **MongoDB:** `localhost:27017` | **Redis:** `localhost:6379`

### 3. Subir o frontend

```bash
cd web
pnpm install
pnpm dev
```

Acesse `http://localhost:5173`. Por padrão, `web/src/lib/api/client.ts` aponta para `http://localhost:8080/api/v1` (pode ser sobrescrito via `PUBLIC_API_BASE_URL`).

### 4. Testes unitários e check do frontend

```bash
dotnet test InovaBank.UnitTests/InovaBank.UnitTests.csproj
cd web && pnpm check
```

---

## Limitações conhecidas e próximos passos

- **Autenticação/autorização:** não há JWT/OAuth2 nos endpoints; qualquer cliente que conheça o `accountId` consegue operar a conta.
- **Consistência da abertura de conta com KYC:** o veredito do Gemini é apenas orientativo na UI; `POST /api/v1/accounts` não bloqueia nem persiste o veredito no servidor.
- **Circuit Breaker na ReceitaWS:** `ReceitaWsService` captura `Exception` genericamente e retorna `503` antes da exceção `BrokenCircuitException` subir ao `GlobalExceptionHandler` — funciona, mas mascara a distinção de circuito aberto nos logs.
- **Configuração de `IConfiguration` no S3:** as origens permitidas de CORS no bucket S3 em `S3FileStorageService` ainda estão fixas para `localhost:5173/4173`.
- **Observabilidade e testes:** faltam OpenTelemetry/tracing distribuído, métricas, testes de integração com Testcontainers e um fluxo de redrive/DLQ automatizado para filas `*_error`.

---

## Autor

[Guilherme Pacheco](https://github.com/DFaltGP)
