using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WunderkindLC.Application.Abstractions;

namespace WunderkindLC.Application.Services.CallRecordings;

/// <summary>
/// Fon xizmati: telefondan yozuv kelishi bilan (<see cref="Wake"/>) uni Opus'ga siqib yopiq Telegram kanalga joylaydi —
/// egasining qarori (2026-12-09): «30 daqiqada emas, tezda». Zaxira sifatida har daqiqada ham tekshiradi (restart,
/// tarmoq xatosi). Shu siklda 1 kundan eski tinglash nusxalari o'chiriladi. Holat bazada — restartga chidamli.
/// </summary>
public sealed class CallRecordingStoreService(
    IServiceScopeFactory scopes, TelegramService telegram, IConfiguration config,
    ILogger<CallRecordingStoreService> logger) : BackgroundService
{
    private static readonly SemaphoreSlim Signal = new(0, 1);

    /// <summary>Yangi audio keldi — kutmasdan ishga tushsin.</summary>
    public static void Wake()
    {
        if (Signal.CurrentCount == 0) { try { Signal.Release(); } catch (SemaphoreFullException) { } }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken); } catch (OperationCanceledException) { return; }
        var host = config["App:Host"] ?? config["APP_HOST"];
        var baseUrl = string.IsNullOrWhiteSpace(host) ? null : (host.StartsWith("http") ? host : "https://" + host);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
                var n = await CallRecordingService.StorePendingAsync(db, telegram, logger, baseUrl, stoppingToken);
                if (n > 0) logger.LogInformation("Qo'ng'iroq yozuvlari Telegram'ga saqlandi: {Count}", n);
                await CallRecordingService.PruneCacheAsync(db, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogWarning(ex, "Qo'ng'iroq yozuvlari xizmati xatosi"); }
            try { await Signal.WaitAsync(TimeSpan.FromMinutes(1), stoppingToken); } catch (OperationCanceledException) { break; }
        }
    }
}
