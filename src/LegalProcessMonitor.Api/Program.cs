using System;
using System.IO;
using System.Threading.RateLimiting;
using LegalProcessMonitor.Api.Hubs;
using LegalProcessMonitor.Api.Middleware;
using LegalProcessMonitor.Api.Security;
using LegalProcessMonitor.Api.Workers;
using LegalProcessMonitor.Domain.Interfaces;
using LegalProcessMonitor.Infrastructure.Configuration;
using LegalProcessMonitor.Infrastructure.Connectors.Alerts;
using LegalProcessMonitor.Infrastructure.Connectors.Cadastros;
using LegalProcessMonitor.Infrastructure.Connectors.DataJud;
using LegalProcessMonitor.Infrastructure.Connectors.Djen;
using LegalProcessMonitor.Infrastructure.Connectors.Esaj;
using LegalProcessMonitor.Infrastructure.Connectors.Inteligencia;
using LegalProcessMonitor.Infrastructure.Connectors.Jurisprudencia;
using LegalProcessMonitor.Infrastructure.Connectors.Resilience;
using LegalProcessMonitor.Infrastructure.Connectors.Rj;
using LegalProcessMonitor.Infrastructure.Documents;
using LegalProcessMonitor.Infrastructure.Repositories;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using MongoDB.Driver;
using Serilog;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

// Observabilidade estruturada (Serilog JSON + CorrelationId via LogContext)
builder.Host.UseSerilog((context, services, configuration) =>
{
    configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .Enrich.WithProperty("Service", "LegalProcessMonitor.Api")
        .WriteTo.Console(new CompactJsonFormatter());
});

// Configurações & validação fail-fast do provedor de banco de dados
var dbProvider = (builder.Configuration["Database:Provider"] ?? "Sqlite").Trim();
if (string.Equals(dbProvider, "PostgreSql", StringComparison.OrdinalIgnoreCase))
{
    var pgConn = builder.Configuration.GetConnectionString("PostgreSql");
    if (string.IsNullOrWhiteSpace(pgConn))
    {
        throw new InvalidOperationException(
            "Database:Provider está configurado como PostgreSql, mas ConnectionStrings:PostgreSql não foi informada. Consulte docs/MIGRACAO-POSTGRESQL.md.");
    }
}
builder.Services.Configure<DataJudSettings>(builder.Configuration.GetSection(DataJudSettings.SectionName));
builder.Services.Configure<MongoSettings>(builder.Configuration.GetSection(MongoSettings.SectionName));

var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();
var jwtSigningKey = jwtSettings.ObterChaveAssinatura(builder.Environment.IsProduction());
builder.Services.AddSingleton(jwtSettings);
builder.Services.AddSingleton(new JwtTokenService(jwtSettings, jwtSigningKey));

// Autenticação JWT + RBAC + Resolução de Tenant Anti-IDOR
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantContext, HttpContextTenantContext>();
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(jwtSigningKey),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });
builder.Services.AddAuthorization();

// Configuração de Controllers, SignalR, HealthChecks, Worker, ProblemDetails (RFC 7807) e OpenAPI
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddSignalR();
builder.Services.AddHostedService<DjenSyncBackgroundWorker>();
builder.Services.AddSingleton<ILegalOpsNotifier, SignalRLegalOpsNotifier>();
builder.Services.AddSingleton<IDossiePdfGenerator, QuestPdfDossieGenerator>();
builder.Services.AddSingleton<IRelatorioExportador, OfficeRelatorioExportador>();
builder.Services.AddControllers();
builder.Services.AddOpenApi();

// Rate Limiting calibrado: isenta healthchecks e SignalR negotiate; 180 req/min por IP para SPA sem falsos 429
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        var path = httpContext.Request.Path.Value ?? string.Empty;
        if (path.StartsWith("/health", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/hubs/", StringComparison.OrdinalIgnoreCase))
        {
            return RateLimitPartition.GetNoLimiter("exempt");
        }

        var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: ip,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = 180,
                QueueLimit = 8,
                Window = TimeSpan.FromMinutes(1)
            });
    });
});

// Configuração de CORS para o Frontend Angular (Localhost, GitHub Pages e domínios extras via CORS_ALLOWED_ORIGINS)
var extraOrigins = (builder.Configuration["CORS_ALLOWED_ORIGINS"] ?? string.Empty)
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

var allowedOrigins = new[] { "http://localhost:4200", "http://localhost:8080", "https://fabioferreira84.github.io" }
    .Concat(extraOrigins)
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAngularDev", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// Registro dos Clientes HTTP e Conectores Oficiais (DataJud CNJ, DJEN/PJe CNJ e e-SAJ)
builder.Services.AddHttpClient<ITribunalConnector, DataJudConnector>();
builder.Services.AddHttpClient<IDjenComunicacaoConnector, DjenComunicacaoConnector>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(20);
    client.DefaultRequestHeaders.Add("Accept", "application/json");
    client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36");
    client.DefaultRequestHeaders.Add("Accept-Language", "pt-BR,pt;q=0.9,en-US;q=0.8,en;q=0.7");
}).AddHttpMessageHandler(sp => new ResilientOutboundHandler(
    maxConcurrency: 4,
    maxRetries: 2,
    logger: sp.GetService<ILogger<ResilientOutboundHandler>>()));
builder.Services.AddHttpClient<IRjTribunaisScraper, RjTribunaisScraper>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
    client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36");
});
builder.Services.AddSingleton<ITribunalDocumentScraper, EsajDocumentScraper>();
builder.Services.AddSingleton<IEsajOabScraper, EsajOabScraper>();
builder.Services.AddSingleton<IMagistradoRepository, InMemoryMagistradoRepository>();
builder.Services.AddHttpClient<IInteligenciaPublicaConnector, InteligenciaPublicaConnector>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(12);
    client.DefaultRequestHeaders.Add("Accept", "application/json");
    client.DefaultRequestHeaders.Add("User-Agent", "LegalProcessMonitor/2.5 (+https://github.com/FabioFerreira84/legal-process-monitor)");
});
builder.Services.AddHttpClient<IWebhookAlertDispatcher, WebhookAlertDispatcher>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(8);
});
builder.Services.AddHttpClient<IJurisprudenciaConnector, DjenJurisprudenciaConnector>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
    client.DefaultRequestHeaders.Add("Accept", "application/json");
}).AddHttpMessageHandler(sp => new ResilientOutboundHandler(
    maxConcurrency: 3,
    maxRetries: 2,
    logger: sp.GetService<ILogger<ResilientOutboundHandler>>()));

builder.Services.AddHttpClient<StjJurisprudenciaConnector>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
    client.DefaultRequestHeaders.Add("Accept", "application/json");
}).AddHttpMessageHandler(sp => new ResilientOutboundHandler(
    maxConcurrency: 3,
    maxRetries: 2,
    logger: sp.GetService<ILogger<ResilientOutboundHandler>>()));
builder.Services.AddTransient<IJurisprudenciaConnector>(sp => sp.GetRequiredService<StjJurisprudenciaConnector>());
builder.Services.AddHttpClient<IBrasilApiConnector, BrasilApiConnector>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.Add("Accept", "application/json");
    client.DefaultRequestHeaders.Add("User-Agent", "LegalProcessMonitor/3.5");
}).AddHttpMessageHandler(sp => new ResilientOutboundHandler(
    maxConcurrency: 4,
    maxRetries: 1,
    logger: sp.GetService<ILogger<ResilientOutboundHandler>>()));

// Persistência Relacional Multi-Tenant em SQLite (Modo WAL)
var sqlitePath = builder.Configuration["Sqlite:DatabasePath"]
    ?? Path.Combine(AppContext.BaseDirectory, "data", "legalmonitor.db");
var sqliteDir = Path.GetDirectoryName(sqlitePath);
if (!string.IsNullOrWhiteSpace(sqliteDir))
{
    Directory.CreateDirectory(sqliteDir);
}
var sqliteConnString = $"Data Source={sqlitePath}";

builder.Services.AddSingleton<IWorkspaceRepository>(_ =>
    new SqliteWorkspaceRepository(sqliteConnString, semearDemoPadrao: true));
builder.Services.AddSingleton<IGestaoEscritorioRepository>(_ =>
    new SqliteGestaoEscritorioRepository(sqliteConnString, semearDemoPadrao: true));
builder.Services.AddSingleton<IUsuarioRepository>(_ =>
    new SqliteUsuarioRepository(sqliteConnString));
builder.Services.AddSingleton<IAuditoriaPrazoRepository>(_ =>
    new SqliteAuditoriaPrazoRepository(sqliteConnString));
builder.Services.AddSingleton<IStatusLinkRepository>(_ =>
    new SqliteStatusLinkRepository(sqliteConnString));
builder.Services.AddSingleton<IApiKeyRepository>(_ =>
    new SqliteApiKeyRepository(sqliteConnString));
builder.Services.AddSingleton<ITpuCatalogRepository>(_ =>
    new SqliteTpuCatalogRepository(sqliteConnString));
builder.Services.AddSingleton<IConectorCacheRepository>(_ =>
    new SqliteConectorCacheRepository(sqliteConnString));
builder.Services.AddSingleton<IPreferenciasUsuarioRepository>(_ =>
    new SqlitePreferenciasUsuarioRepository(sqliteConnString));
builder.Services.AddSingleton<IProcessoTagRepository>(_ =>
    new SqliteProcessoTagRepository(sqliteConnString));
builder.Services.AddSingleton<IAtividadeWorkspaceRepository>(_ =>
    new SqliteAtividadeWorkspaceRepository(sqliteConnString));
builder.Services.AddSingleton<IProdutividadeRepository>(_ =>
    new SqliteProdutividadeRepository(sqliteConnString));
builder.Services.AddSingleton<SqliteAlertasESessaoRepositories>(_ =>
    new SqliteAlertasESessaoRepositories(sqliteConnString));
builder.Services.AddSingleton<IRegraAlertaDjenRepository>(sp =>
    sp.GetRequiredService<SqliteAlertasESessaoRepositories>());
builder.Services.AddSingleton<IRefreshTokenRepository>(sp =>
    sp.GetRequiredService<SqliteAlertasESessaoRepositories>());
builder.Services.AddSingleton<IPoloEscritorioRepository>(_ =>
    new SqlitePoloEscritorioRepository(sqliteConnString));

// Configuração de Persistência de Processos (MongoDB com Fallback Relacional Durável em SQLite)
var activeStorageMode = "SQLite-WAL";
var mongoSettings = builder.Configuration.GetSection(MongoSettings.SectionName).Get<MongoSettings>() ?? new MongoSettings();
builder.Services.AddSingleton<IProcessoRepository>(sp =>
{
    var logger = sp.GetRequiredService<ILogger<MongoProcessoRepository>>();
    try
    {
        var settings = MongoClientSettings.FromConnectionString(mongoSettings.ConnectionString);
        settings.ServerSelectionTimeout = TimeSpan.FromMilliseconds(1000);
        settings.ConnectTimeout = TimeSpan.FromMilliseconds(1000);

        var client = new MongoClient(settings);
        var db = client.GetDatabase(mongoSettings.DatabaseName);

        db.RunCommand<MongoDB.Bson.BsonDocument>(new MongoDB.Bson.BsonDocument("ping", 1));

        activeStorageMode = "MongoDB";
        logger.LogInformation("Conectado ao MongoDB com sucesso em {DatabaseName}", mongoSettings.DatabaseName);
        return new MongoProcessoRepository(db, sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<MongoSettings>>(), logger);
    }
    catch (Exception ex)
    {
        activeStorageMode = "SQLite-WAL";
        logger.LogInformation("MongoDB não configurado ({Msg}). Ativando repositório relacional SQLite durável em {SqlitePath}.", ex.Message, sqlitePath);
        return new SqliteProcessoRepository(sqliteConnString);
    }
});

var app = builder.Build();

// Executa migrations versionadas (tabela schema_migrations) de forma idempotente no boot
new SqliteSchemaMigrator(sqliteConnString).AplicarPendentes();

// CorrelationId em todas as requisições + Serilog request logging estruturado
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseSerilogRequestLogging();

// Tratamento global de exceções em formato RFC 7807 (ProblemDetails)
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Security Headers Middleware
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});

app.UseCors("AllowAngularDev");
app.UseRateLimiter();
app.UseAuthentication();

// Autenticação real por X-Api-Key (SHA-256) para integrações ERP/MCP quando não houver Bearer JWT
app.Use(async (ctx, next) =>
{
    if (ctx.User?.Identity?.IsAuthenticated != true
        && ctx.Request.Headers.TryGetValue("X-Api-Key", out var rawKeyValues))
    {
        var rawKey = rawKeyValues.ToString().Trim();
        if (!string.IsNullOrWhiteSpace(rawKey))
        {
            var apiKeyRepo = ctx.RequestServices.GetRequiredService<IApiKeyRepository>();
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(rawKey))).ToLowerInvariant();
            var meta = await apiKeyRepo.ValidarERegistrarUsoAsync(hash, ctx.RequestAborted);
            if (meta is not null)
            {
                var claims = new[]
                {
                    new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, $"apikey:{meta.Id}"),
                    new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, meta.Nome),
                    new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, LegalProcessMonitor.Domain.Entities.PerfisUsuario.Advogado),
                    new System.Security.Claims.Claim("tenant_id", meta.TenantId),
                    new System.Security.Claims.Claim("api_key_scope", meta.Escopo)
                };
                ctx.User = new System.Security.Claims.ClaimsPrincipal(
                    new System.Security.Claims.ClaimsIdentity(claims, "ApiKey"));
            }
        }
    }
    await next();
});

app.UseAuthorization();

// #17 Fail-closed em produção: exige JWT em rotas /api/* se a flag não for explicitamente desativada
var enforceAuthOnLegacy = builder.Configuration.GetValue<bool?>("Auth:EnforceOnLegacyRoutes")
    ?? app.Environment.IsProduction();
if (enforceAuthOnLegacy)
{
    app.Use(async (ctx, next) =>
    {
        var path = ctx.Request.Path.Value ?? string.Empty;
        var isPublic = !path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/api/auth/", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/api/status-links/publico/", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/api/health", StringComparison.OrdinalIgnoreCase);

        if (!isPublic && ctx.User?.Identity?.IsAuthenticated != true)
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await ctx.Response.WriteAsJsonAsync(new
            {
                status = 401,
                title = "Autenticação obrigatória.",
                detail = "Auth:EnforceOnLegacyRoutes está ativo neste ambiente."
            });
            return;
        }
        await next();
    });
}

// Endpoints de Healthcheck (liveness/readiness Kubernetes + /healthz compatível)
app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");
app.MapGet("/healthz", () => Results.Ok(new
{
    status = "healthy",
    service = "LegalProcessMonitor.Api",
    storage = activeStorageMode,
    timestampUtc = DateTime.UtcNow
}));

app.MapControllers();
app.MapHub<LegalOpsHub>(LegalOpsHub.HubPath);

app.Run();

public partial class Program { }
