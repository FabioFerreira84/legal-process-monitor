# ⚖️ LexFerreira • LegalProcess Monitor (v4.0)

[![Live Demo](https://img.shields.io/badge/Demo-GitHub%20Pages-brightgreen.svg)](https://fabioferreira84.github.io/legal-process-monitor/)
[![.NET 9](https://img.shields.io/badge/.NET-9.0-purple.svg)](https://dotnet.microsoft.com/)
[![Angular 21](https://img.shields.io/badge/Angular-21-red.svg)](https://angular.dev/)
[![PRs Merged](https://img.shields.io/badge/PRs%20Merged-52-c9a24b.svg)](https://github.com/FabioFerreira84/legal-process-monitor/pulls)
[![Tests](https://img.shields.io/badge/Tests-130%2B%20xUnit%20%7C%2012%20Vitest%20%7C%209%20Calc-success.svg)](#testes-e-qualidade)

Plataforma **LegalOps** full-stack (Monólito Modular em **.NET 9** + **Angular 21**) com **zero mock**: do acompanhamento oficial de publicações (**DJEN/CNJ, STJ, DataJud, BrasilAPI**) até **Agenda Forense**, **Kanban com Drag & Drop**, **Financeiro com baixa em 1 clique**, **Jurisprudência oficial** e **Gerador de Peças em Word (`.docx`)** preenchido com dados reais do cliente e do processo.

## Arquitetura (Monólito Modular)

```mermaid
flowchart LR
  UI["Angular 21\n(14+ Standalone Components + API_BASE_URL + JWT + Vitest)"] -->|HTTPS / REST + WS| API[".NET 9 API\n(JWT + RBAC + X-Api-Key SHA-256 + Serilog + RateLimiter)"]
  API --> HUB["SignalR Hub\n(/hubs/legalops — anti-IDOR)"]
  API --> DOCS["Exportações Reais\n(QuestPDF · ClosedXML .xlsx · OpenXML .docx · .ics RFC 5545)"]
  API --> WORKER["BackgroundService\n(DjenSyncBackgroundWorker)"]
  API --> DB[("SQLite-WAL + SqliteSchemaMigrator\n(Append-Only Triggers + SHA-256)")]
  API --> PG[("PostgreSQL 16 + Redis 7\n(docker-compose / k8s ready)")]
  API -->|ResilientOutboundHandler / Polly| EXT["Fontes Oficiais\n(DataJud · DJEN/CNJ · STJ · BrasilAPI)"]
```

## Principais módulos entregues

- **Triagem de Publicações (`Inbox`):**
  - Tela cheia em 2 colunas (**Publicações DJEN** + **Watchlist**) com filtros `Todas | A tratar | No Kanban`.
  - **`ClassificadorPublicacaoDjen` (`POST /api/publicacoes/classificar`):** identifica tipo de ato, urgência, prazo **explícito** em dias (nunca inventa prazo) e calcula data fatal via `CalculadoraPrazoForense`.
- **Prazos (`Quadro` & `Agenda Forense`):**
  - **Kanban** com **HTML5 Drag & Drop** entre 4 colunas (`Intimação → Elaboração → Revisão → Protocolado`).
  - **Agenda Forense** mensal moderna com **dots coloridos por criticidade**, destaque de **feriados nacionais e Recesso Forense (Art. 220 CPC)** e botão **`Adicionar ao Calendário (.ics)`** usando a data fatal real (alarmes D-2 e D-1).
- **Gerador de Peças & Diagnóstico por Polo (`POST /api/pecas/*`):**
  - Persistência do **Polo do Escritório (`Autor` | `Réu`)** por processo (`processo_polo_escritorio`).
  - **10 modelos estruturados (CPC/2015)** — 4 comuns, 3 Polo Ativo, 3 Polo Passivo — com **mail-merge determinístico** dos dados reais de `Contatos`, `Processo` e `Escritório`.
  - Prévia ao vivo listando **`Campos Preenchidos`** vs **`Campos Pendentes`** e exportação real **`.docx` (`OpenXML`)**.
- **Jurisprudência, Jurimetria & Catálogo TPU/CNJ:**
  - Busca oficial em **DJEN/CNJ** e **STJ** com botão **`Salvar como Precedente`** direto no Banco de Teses.
  - **Jurimetria descritiva real** isolada por tenant (`média`, `mediana`, `mín–máx`, gargalos por Vara/Câmara e alerta de processos parados ≥ 90d, com **`N` explícito**).
  - **Catálogo TPU/CNJ** nativo em SQLite com busca sem acento, importador em lote (`Admin`) e **Checklist Processual interativo**.
- **Clientes, Fornecedores & Financeiro:**
  - Consulta oficial **CNPJ / CEP (BrasilAPI)** com endereço persistido no contato e **Exportação LGPD Art. 18**.
  - **Baixa rápida (`Dar baixa` → Pago)**, filtros `Todos / Pendentes / Pagos`, **Margem Real por Processo** e planilhas **Excel (`.xlsx` / `ClosedXML`)**.
- **Segurança, Governança & Observabilidade:**
  - `JWT HS256` + `Refresh Token` com rotação/revogação, RBAC **`[Authorize(Roles = "Admin")]`** em backup/importação TPU, **`fail-closed` em produção** (`appsettings.Production.json`), autenticação real **`X-Api-Key` (SHA-256)** e **SignalR anti-IDOR**.
  - `RateLimiter` calibrado (isenta `/health*` e `/hubs/*`; `180 req/min` para SPA).
  - `SqliteSchemaMigrator` versionado (`schema_migrations`), backup online (`VACUUM INTO` + SHA-256), auditoria append-only com triggers SQLite e **Serilog JSON + `CorrelationId`**.
  - Servidor **MCP** standalone em `mcp/lexferreira-mcp/`.

## Testes e Qualidade

- **Backend .NET 9:** `130+` testes xUnit + `WebApplicationFactory<Program>` (`401` / `403` / `200` / `400 ProblemDetails`, isolamento anti-IDOR, migrations, classificador DJEN e `.docx` OpenXML) — `0 warnings, 0 errors` em `Release`.
- **Frontend Angular 21:** `12/12` testes **Vitest** + `9/9` testes `calculadora-prazo.spec.ts` + `ng build` limpo (`Initial total: 270.76 kB`, zero URLs hardcoded de API e zero `style=` inline estático em `app.html`).
- **CI/CD:** GitHub Actions executando build `.NET 9`, testes + cobertura, **Vitest**, testes da calculadora e build de produção Angular.

## Como executar localmente

```bash
# Backend (.NET 9)
dotnet build LegalProcessMonitor.sln --configuration Release
dotnet test tests/LegalProcessMonitor.Tests/LegalProcessMonitor.Tests.csproj --configuration Release
dotnet run --project src/LegalProcessMonitor.Api --launch-profile http --configuration Release

# Frontend (Angular 21)
cd frontend
npm ci
npm run test:unit
npx tsx --test src/app/utils/calculadora-prazo.spec.ts
npm run build
npm start

# Docker Compose (API + PostgreSQL 16 + Redis 7)
export JWT_SIGNING_KEY="defina-uma-chave-com-pelo-menos-32-caracteres"
docker compose up --build
```

## Piloto real com advogados
Consulte o roteiro objetivo de 7 dias em [docs/ROTEIRO-VALIDACAO-ADVOGADOS.md](docs/ROTEIRO-VALIDACAO-ADVOGADOS.md).
