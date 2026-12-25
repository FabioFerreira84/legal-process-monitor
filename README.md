# ⚖️ LexFerreira • LegalProcess Monitor (v3.5)

[![Live Demo](https://img.shields.io/badge/Demo-GitHub%20Pages-brightgreen.svg)](https://fabioferreira84.github.io/legal-process-monitor/)
[![.NET 9](https://img.shields.io/badge/.NET-9.0-purple.svg)](https://dotnet.microsoft.com/)
[![Angular 21](https://img.shields.io/badge/Angular-21-red.svg)](https://angular.dev/)
[![Tests](https://img.shields.io/badge/Tests-89%20xUnit%20%7C%209%20Front-success.svg)](#testes-e-qualidade)

Plataforma LegalOps full-stack (Monólito Modular em **.NET 9** + **Angular 21**) focada em **controle auditável de prazos forenses**, **transparência para o cliente sem senha**, **rentabilidade real por processo** e **API aberta com isolamento multi-tenant**.

## Arquitetura (Monólito Modular)

```mermaid
flowchart LR
  UI["Angular 21\n(Sidebar responsiva + JWT Interceptor + SignalR)"] -->|HTTPS / REST + WS| API[".NET 9 API\n(JWT + RBAC + Serilog JSON + CorrelationId)"]
  API --> HUB["SignalR Hub\n(/hubs/legalops)"]
  API --> PDF["QuestPDF\n(Dossiê + Selo SHA-256)"]
  API --> WORKER["BackgroundService\n(DjenSyncBackgroundWorker)"]
  API --> DB[("MongoDB / SQLite-WAL\n(Append-Only Audit Triggers)")]
  API --> PG[("PostgreSQL 16 + Redis 7\n(docker-compose / k8s ready)")]
  API -->|Polly 8| EXT["Fontes Oficiais\n(DataJud / DJEN / e-SAJ)"]
```

## Principais módulos entregues

- **Autenticação & Segurança (`AuthController`, `ITenantContext`):**
  - `JWT HS256` + RBAC (`Admin`, `Advogado`, `Estagiario`), senhas em **PBKDF2-SHA256** (100k iterações + comparação em tempo constante).
  - Prevenção de **IDOR**: requisições autenticadas derivam `tenant_id` e `conferidoPor` sempre dos claims assinados do JWT.
  - Erros padronizados em **RFC 7807 (`ProblemDetails`)** + **Rate Limiting** por IP + **Security Headers**.
- **Observabilidade & Infraestrutura:**
  - **Serilog** estruturado (`CompactJsonFormatter`) + **`CorrelationIdMiddleware`** (`X-Correlation-Id`).
  - Health checks nativos (`/health/live`, `/health/ready`, `/healthz`), `DjenSyncBackgroundWorker` configurável.
  - **`docker-compose.yml`** com `postgres:16-alpine` e `redis:7-alpine` + manifestos **`k8s/`** (`deployment.yaml`, `service.yaml`).
- **4 Pilares de Diferenciação Jurídica:**
  1. **Margem Real por Processo (`GET /api/gestao/rentabilidade`):** cruza honorários − custas/despesas por CNJ e exibe tabela responsiva no `Financeiro`.
  2. **Prazo Auditável (`POST /api/auditoria-prazos`):** hash **SHA-256** determinístico, tabela **append-only** com **triggers SQLite bloqueando `UPDATE`/`DELETE`**, e selo criptográfico no PDF (`QuestPDF`).
  3. **Status Link sem senha + WhatsApp (`POST /api/status-links` / `GET /api/publico/status/{token}`):** token 256-bit CSPRNG armazenado apenas como hash SHA-256, expiração, revogação imediata e zero vazamento de dados internos.
  4. **API Keys & Assistente com Fonte (`POST /api/api-keys` / `POST /api/assistente/consultar`):** chaves `lf_live_...` revogáveis e consultas estritamente ancoradas nos dados do próprio workspace (zero alucinação quando não há fonte).
- **Tempo real & PDF próprio:**
  - **SignalR** multi-tenant (`/hubs/legalops`) + **QuestPDF** (`GET /api/processos/{cnj}/exportar-pdf`).
- **Gestão Comercial:** **Clientes**, **Fornecedores** e **Lançamentos Financeiros** vinculados a processos CNJ.
- **Design System & Responsividade:** Tokens **LexFerreira** (`frontend/src/app/ui/tokens.css`), sidebar esquerda colapsável + drawer mobile, validado em `1440×900`, `1024×768` e `390×844`.

## Decisões Arquiteturais (ADRs resumidas)

- **Monólito Modular em vez de 6 microsserviços:** mantém deploy simples, baixo custo e fronteiras limpas por módulo (`Auth`, `Gestao`, `Auditoria`, `StatusLinks`, `ApiKeys`, `Pdf`), pronto para extrair workers/serviços só quando houver carga real.
- **Tokens e API Keys sempre hashed (`SHA-256`):** vazamento de banco não expõe links ativos nem chaves de integração.
- **Imutabilidade no banco:** além do contrato C# append-only, triggers SQL impedem adulteração acidental ou maliciosa do histórico de prazos.
- **Templates legais:** rascunhos de Termos e LGPD em `docs/legal/` (revisar com advogado/DPO antes de uso comercial).

## Testes e Qualidade

- **Backend .NET 9:** `89/89` testes xUnit + `WebApplicationFactory<Program>` (`0` avisos / `0` erros em `Release`).
- **Frontend Angular 21:** `9/9` testes unitários + `ng build` de produção.
- **CI/CD:** GitHub Actions rodando build, testes e upload de cobertura (`dotnet-coverage`).

```bash
# Backend
dotnet build LegalProcessMonitor.sln --configuration Release
dotnet test tests/LegalProcessMonitor.Tests/LegalProcessMonitor.Tests.csproj --configuration Release

# Frontend
cd frontend
npm ci
npx tsx --test src/app/utils/calculadora-prazo.spec.ts
npm run build

# Docker Compose (API + PostgreSQL 16 + Redis 7)
export JWT_SIGNING_KEY="defina-uma-chave-com-pelo-menos-32-caracteres"
docker compose up --build
```
