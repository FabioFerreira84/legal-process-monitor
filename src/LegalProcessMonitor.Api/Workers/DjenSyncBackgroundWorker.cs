using System;
using System.Threading;
using System.Threading.Tasks;
using LegalProcessMonitor.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LegalProcessMonitor.Api.Workers;

/// <summary>
/// Worker em segundo plano para rotinas periódicas de monitoramento DJEN/LegalOps.
/// Desabilitado por padrão em dev/teste (Workers:DjenSyncEnabled=false).
/// </summary>
public sealed class DjenSyncBackgroundWorker : BackgroundService
{
    private readonly IConfiguration _configuration;
    private readonly ILegalOpsNotifier _notifier;
    private readonly ILogger<DjenSyncBackgroundWorker> _logger;

    public DjenSyncBackgroundWorker(
        IConfiguration configuration,
        ILegalOpsNotifier notifier,
        ILogger<DjenSyncBackgroundWorker> logger)
    {
        _configuration = configuration;
        _notifier = notifier;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var enabled = _configuration.GetValue("Workers:DjenSyncEnabled", false);
        if (!enabled)
        {
            _logger.LogInformation("DjenSyncBackgroundWorker desabilitado (Workers:DjenSyncEnabled=false).");
            return;
        }

        var intervalMinutes = Math.Clamp(_configuration.GetValue("Workers:IntervalMinutes", 30), 1, 1440);
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(intervalMinutes));

        _logger.LogInformation("DjenSyncBackgroundWorker iniciado com intervalo de {IntervalMinutes} min.", intervalMinutes);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await _notifier.NotificarTenantAsync(
                    "escritorio-ferreira",
                    new LegalOpsEvento(
                        Tipo: "worker_heartbeat",
                        TenantId: "escritorio-ferreira",
                        Titulo: "Sincronização agendada",
                        Mensagem: "Ciclo periódico do worker concluído.",
                        TimestampUtc: DateTime.UtcNow),
                    stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro durante execução do ciclo do DjenSyncBackgroundWorker.");
            }
        }
    }
}
