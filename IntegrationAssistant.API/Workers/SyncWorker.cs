using IntegrationAssistant.Application.Services;

namespace IntegrationAssistant.API.Workers;

public class SyncWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<SyncWorker> _logger;

    public SyncWorker(IServiceProvider serviceProvider, ILogger<SyncWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Background Sync Worker başlatıldı.");

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var syncService = scope.ServiceProvider.GetRequiredService<ISyncService>();
            
            _logger.LogInformation("Tedarikçi (Mock API) verileri çekilip senkronizasyon başlatılıyor...");
            
            await syncService.RunSyncAsync();
            
            _logger.LogInformation("Senkronizasyon işlemi başarıyla tamamlandı.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Senkronizasyon motoru çalışırken kritik bir hata oluştu!");
        }
    }
}