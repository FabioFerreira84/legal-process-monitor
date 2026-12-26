# Migração SQLite → PostgreSQL (Produção SaaS Multi-Réplica)

O repositório opera em **SQLite** por padrão (`Database:Provider = "Sqlite"`) para execução local e piloto de escritório único com zero infraestrutura externa.

Quando houver necessidade de múltiplas réplicas, escrita concorrente intensa ou backup gerenciado (RDS / Supabase / Neon / Cloud SQL), siga este roteiro:

## 1. Subir PostgreSQL 16 localmente
```bash
docker compose -f docker-compose.yml -f docker-compose.postgres.yml up -d postgres
```

## 2. Configuração fail-fast
A API valida `Database:Provider` no startup:
- `"Sqlite"` (padrão): usa o arquivo configurado em `ConnectionStrings:Sqlite`.
- `"PostgreSql"`: exige `ConnectionStrings:PostgreSql` definida e **interrompe o startup** imediatamente se estiver ausente (nunca faz fallback silencioso para SQLite).

## 3. Variáveis de ambiente obrigatórias em produção
```bash
Database__Provider=PostgreSql
ConnectionStrings__PostgreSql="Host=<host>;Port=5432;Database=legalops;Username=<user>;Password=<secret>;SSL Mode=Require"
Auth__EnforceOnLegacyRoutes=true
Jwt__SecretKey="<min-32-bytes-random>"
```

## 4. Schema de paridade (DDL PostgreSQL)
```sql
CREATE TABLE IF NOT EXISTS usuarios (
  id TEXT PRIMARY KEY,
  tenant_id TEXT NOT NULL,
  email TEXT NOT NULL UNIQUE,
  nome TEXT NOT NULL,
  role TEXT NOT NULL,
  password_hash TEXT NOT NULL,
  email_verificado BOOLEAN NOT NULL DEFAULT FALSE,
  criado_em_utc TIMESTAMPTZ NOT NULL
);

CREATE TABLE IF NOT EXISTS refresh_tokens (
  token_hash TEXT PRIMARY KEY,
  usuario_id TEXT NOT NULL REFERENCES usuarios(id) ON DELETE CASCADE,
  tenant_id TEXT NOT NULL,
  expira_em_utc TIMESTAMPTZ NOT NULL,
  revogado BOOLEAN NOT NULL DEFAULT FALSE,
  criado_em_utc TIMESTAMPTZ NOT NULL
);

CREATE TABLE IF NOT EXISTS auth_action_tokens (
  token_hash TEXT PRIMARY KEY,
  usuario_id TEXT NOT NULL REFERENCES usuarios(id) ON DELETE CASCADE,
  tipo TEXT NOT NULL, -- 'reset_password' | 'verify_email'
  expira_em_utc TIMESTAMPTZ NOT NULL,
  usado BOOLEAN NOT NULL DEFAULT FALSE,
  criado_em_utc TIMESTAMPTZ NOT NULL
);
```

## 5. Observabilidade em produção
- Todos os logs já saem em **Serilog JSON compacto** com `CorrelationId` (`X-Correlation-Id`).
- Exporte stdout para Datadog / Loki / Grafana Cloud / OpenTelemetry Collector.
- Configure alerta em `GET /health/ready` (5xx por 2 min) e latência P95 > 2000ms.
