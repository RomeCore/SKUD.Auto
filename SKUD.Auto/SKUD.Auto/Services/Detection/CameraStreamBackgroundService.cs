using Microsoft.EntityFrameworkCore;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Nager.VideoStream;
using SKUD.Auto.Data;
using SKUD.Auto.Data.Models;

namespace SKUD.Auto.Services.Detection;

/// <summary>
/// BackgroundService для запуска и управления RTSP-потоками с камер.
/// Для каждой активной камеры запускается отдельный поток чтения кадров через Nager.VideoStream.
/// </summary>
public class CameraStreamBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<CameraStreamBackgroundService> _logger;
    private readonly Dictionary<int, CameraStreamState> _streams = new();

    public CameraStreamBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<CameraStreamBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    private record CameraStreamState(
        Camera Camera,
        string GateControllerName,
        int RelayId);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("CameraStreamBackgroundService запущен");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RefreshStreamsAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при обновлении потоков камер");
            }

            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }

        foreach (var cts in _streams.Values)
            cts.Deconstruct(out _, out _, out _);
    }

    private async Task RefreshStreamsAsync(CancellationToken stoppingToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var activeCameras = await dbContext.Cameras
            .Where(c => c.Status == CameraStatus.Active && !string.IsNullOrEmpty(c.StreamUrl))
            .Include(c => c.Checkpoint)
            .ToListAsync(stoppingToken);

        // Запускаем новые камеры
        foreach (var camera in activeCameras)
        {
            if (!_streams.ContainsKey(camera.Id))
            {
                var state = new CameraStreamState(
                    camera,
                    GateControllerName: "Центральный",
                    RelayId: 1);

                _streams[camera.Id] = state;
                StartCameraStream(state, stoppingToken);
            }
        }

        // Останавливаем удалённые/деактивированные камеры
        var toRemove = _streams.Keys
            .Where(id => activeCameras.All(c => c.Id != id))
            .ToList();

        foreach (var id in toRemove)
        {
            if (_streams.TryGetValue(id, out var state))
            {
                _streams.Remove(id);
                _logger.LogInformation("Поток камеры #{CameraId} ({Name}) остановлен",
                    id, state.Camera.Name);
            }
        }
    }

    private void StartCameraStream(CameraStreamState state, CancellationToken stoppingToken)
    {
        var camera = state.Camera;
        _logger.LogInformation("Запуск потока камеры #{CameraId} ({Name}): {Url}",
            camera.Id, camera.Name, camera.StreamUrl);

        Task.Run(async () =>
        {
            try
            {
                await ProcessCameraStreamAsync(state, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("Поток камеры #{CameraId} ({Name}) завершён",
                    camera.Id, camera.Name);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка в потоке камеры #{CameraId} ({Name})",
                    camera.Id, camera.Name);
            }
        }, stoppingToken);
    }

    private async Task ProcessCameraStreamAsync(
        CameraStreamState state,
        CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var pipeline = scope.ServiceProvider.GetRequiredService<DetectionPipelineService>();

        var camera = state.Camera;
        var inputSource = new StreamInputSource(camera.StreamUrl);
        var client = new VideoStreamClient();

        var frameCount = 0;
        var lastProcessTime = DateTime.MinValue;
        var minInterval = TimeSpan.FromMilliseconds(500);

        client.NewImageReceived += (imageData) =>
        {
            if (ct.IsCancellationRequested)
                return;

            var now = DateTime.UtcNow;
            if (now - lastProcessTime < minInterval)
                return;

            lastProcessTime = now;
            frameCount++;

            _ = ProcessFrameAsync(pipeline, camera, imageData, frameCount, ct);
        };

        await client.StartFrameReaderAsync(
            inputSource,
            OutputImageFormat.Bmp,
            ct);
    }

    private static async Task ProcessFrameAsync(
        DetectionPipelineService pipeline,
        Camera camera,
        byte[] imageData,
        int frameCount,
        CancellationToken ct)
    {
        try
        {
            var result = await pipeline.ProcessFrameAsync(
                imageData,
                checkpointId: camera.CheckpointId,
                cameraId: camera.Id,
                gateControllerName: "Центральный",
                relayId: 1,
                ct);

            if (result.PlateNumber != null)
            {
                // В реальном приложении тут можно сохранять фото в FileStorage
            }
        }
        catch (Exception ex)
        {
            // Логи уже внутри pipeline
            Console.Error.WriteLine($"[{camera.Name}] Кадр #{frameCount}: {ex.Message}");
        }
    }
}
