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
/// Использует ControllerName и RelayId из связанного Checkpoint.
/// </summary>
public class CameraStreamBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<CameraStreamBackgroundService> _logger;
    private readonly Dictionary<int, CameraStreamState> _streams = new();
    private readonly object _lock = new();

    /// <summary>
    /// Ограничение частоты обработки кадров: 2 FPS (кадр не чаще чем раз в 500 мс).
    /// </summary>
    private static readonly TimeSpan FrameRateLimit = TimeSpan.FromMilliseconds(1000);

    /// <summary>
    /// Сигнал для немедленного обновления потоков (вызывается извне, например, при изменении камер в БД).
    /// </summary>
    private TaskCompletionSource<bool>? _refreshSignal;

    public CameraStreamBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<CameraStreamBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    private sealed class CameraStreamState
    {
        public Camera Camera { get; }
        public string GateControllerName { get; }
        public int RelayId { get; }
        public CancellationTokenSource Cts { get; }

        public CameraStreamState(Camera camera, string gateControllerName, int relayId)
        {
            Camera = camera;
            GateControllerName = gateControllerName;
            RelayId = relayId;
            Cts = new CancellationTokenSource();
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("CameraStreamBackgroundService запущен");

        // Первый немедленный запуск — без задержки в 30 секунд [ИСПРАВЛЕНИЕ #6]
        try
        {
            await RefreshStreamsAsync(stoppingToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при первичном обновлении потоков камер");
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Ждём либо 30 секунд, либо внешний сигнал TriggerRefresh()
                var signal = GetOrCreateSignal();
                await Task.WhenAny(
                    Task.Delay(TimeSpan.FromSeconds(30), stoppingToken),
                    signal.Task);
                await RefreshStreamsAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при обновлении потоков камер");
            }
        }

        // Остановка всех потоков при завершении сервиса [ИСПРАВЛЕНИЕ #4]
        await StopAllStreamsAsync();
    }

    private async Task RefreshStreamsAsync(CancellationToken stoppingToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var activeCameras = await dbContext.Cameras
            .Where(c => c.Status == CameraStatus.Active && !string.IsNullOrEmpty(c.StreamUrl))
            .Include(c => c.Checkpoint)
            .ToListAsync(stoppingToken);

        // Запускаем новые камеры [ИСПРАВЛЕНИЕ #1: используем ControllerName/RelayId из Checkpoint]
        foreach (var camera in activeCameras)
        {
            if (!_streams.ContainsKey(camera.Id))
            {
                var controllerName = GetControllerName(camera);
                var relayId = GetRelayId(camera);

                _logger.LogInformation(
                    "Камера #{CameraId} ({Name}) → КПП «{Checkpoint}», контроллер «{Controller}», реле #{RelayId}",
                    camera.Id, camera.Name, camera.Checkpoint?.Name, controllerName, relayId);

                var state = new CameraStreamState(camera, controllerName, relayId);

                lock (_lock)
                {
                    _streams[camera.Id] = state;
                }

                StartCameraStream(state, stoppingToken);
            }
        }

        // Останавливаем удалённые/деактивированные камеры [ИСПРАВЛЕНИЕ #4: корректная отмена]
        List<int> toRemove;
        lock (_lock)
        {
            toRemove = _streams.Keys
                .Where(id => activeCameras.All(c => c.Id != id))
                .ToList();
        }

        foreach (var id in toRemove)
        {
            await StopCameraStreamAsync(id);
        }
    }

    /// <summary>
    /// Извлекает имя контроллера из связанного КПП. Если не задано — «Центральный» по умолчанию.
    /// </summary>
    private static string GetControllerName(Camera camera)
    {
        if (camera.Checkpoint != null && !string.IsNullOrWhiteSpace(camera.Checkpoint.ControllerName))
            return camera.Checkpoint.ControllerName;

        // Запасной вариант — ищем КПП по имени в конфигурации
        if (camera.Checkpoint != null && !string.IsNullOrWhiteSpace(camera.Checkpoint.Name))
            return camera.Checkpoint.Name;

        return "Центральный";
    }

    /// <summary>
    /// Извлекает RelayId из связанного КПП. Если не задано — 1.
    /// </summary>
    private static int GetRelayId(Camera camera)
    {
        if (camera.Checkpoint != null && !string.IsNullOrWhiteSpace(camera.Checkpoint.RelayId))
        {
            if (int.TryParse(camera.Checkpoint.RelayId, out var parsed))
                return parsed;
        }

        return 1;
    }

    private void StartCameraStream(CameraStreamState state, CancellationToken stoppingToken)
    {
        var camera = state.Camera;
        _logger.LogInformation("Запуск потока камеры #{CameraId} ({Name}): {Url}",
            camera.Id, camera.Name, camera.StreamUrl);

        // Создаём связанный токен: отмена при остановке сервиса ИЛИ при удалении камеры
        var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, state.Cts.Token);

        Task.Run(async () =>
        {
            try
            {
                await ProcessCameraStreamAsync(state, linkedCts.Token);
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("Поток камеры #{CameraId} ({Name}) завершён (отмена)",
                    camera.Id, camera.Name);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка в потоке камеры #{CameraId} ({Name})",
                    camera.Id, camera.Name);
            }
            finally
            {
                linkedCts.Dispose();
            }
        }, CancellationToken.None); // Не передаём stoppingToken в Task.Run — используем linkedCts внутри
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

        client.NewImageReceived += (imageData) =>
        {
            if (ct.IsCancellationRequested)
                return;

            _logger.LogInformation($"Получен кадр от камеры #{camera.Id} ({camera.Name}) в {DateTime.UtcNow}");

			var now = DateTime.UtcNow;
            if (now - lastProcessTime < FrameRateLimit)
                return;

            lastProcessTime = now;
            frameCount++;

            var timeStart = DateTime.UtcNow;
			ProcessFrameAsync(pipeline, state, imageData, frameCount, ct).ContinueWith(t =>
			{
				_logger.LogInformation($"Обработка кадра от камеры #{camera.Id} ({camera.Name}) завершена за {DateTime.UtcNow - timeStart}. Общее количество обработанных кадров: {frameCount}.");
			});
		};

        await client.StartFrameReaderAsync(
            inputSource,
            OutputImageFormat.Bmp,
            ct);
    }

    /// <summary>
    /// [ИСПРАВЛЕНИЕ #1] Используем ControllerName и RelayId из состояния (получены из Checkpoint),
    /// а не хардкодные «Центральный»/1.
    /// </summary>
    private static async Task ProcessFrameAsync(
        DetectionPipelineService pipeline,
        CameraStreamState state,
        byte[] imageData,
        int frameCount,
        CancellationToken ct)
    {
        try
        {
            var result = await pipeline.ProcessFrameAsync(
                imageData,
                checkpointId: state.Camera.CheckpointId,
                cameraId: state.Camera.Id,
                gateControllerName: state.GateControllerName,
                relayId: state.RelayId,
                ct);

            if (result.PlateNumber != null)
            {
                // В реальном приложении тут можно сохранять фото в FileStorage
            }
        }
        catch (Exception ex)
        {
            // Логи уже внутри pipeline
            Console.Error.WriteLine($"[{state.Camera.Name}] Кадр #{frameCount}: {ex.Message}");
        }
    }

    /// <summary>
    /// [ИСПРАВЛЕНИЕ #4] Корректная остановка потока конкретной камеры через CancellationTokenSource.
    /// </summary>
    private async Task StopCameraStreamAsync(int cameraId)
    {
        CameraStreamState? state;
        lock (_lock)
        {
            if (!_streams.TryGetValue(cameraId, out state))
                return;
            _streams.Remove(cameraId);
        }

        _logger.LogInformation("Остановка потока камеры #{CameraId} ({Name})...",
            cameraId, state.Camera.Name);

        try
        {
            state.Cts.Cancel();
            // Даём потоку немного времени на корректное завершение
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Ошибка при остановке потока камеры #{CameraId}", cameraId);
        }
        finally
        {
            try { state.Cts.Dispose(); }
            catch { /* игнорируем */ }
        }

        _logger.LogInformation("Поток камеры #{CameraId} ({Name}) остановлен",
            cameraId, state.Camera.Name);
    }

    /// <summary>
    /// Немедленно запускает обновление потоков камер. Вызывается извне (например, из CameraService при CRUD).
    /// </summary>
    public void TriggerRefresh()
    {
        var signal = Interlocked.Exchange(ref _refreshSignal, null);
        if (signal != null)
        {
            signal.TrySetResult(true);
        }
    }

    private TaskCompletionSource<bool> GetOrCreateSignal()
    {
        var signal = Volatile.Read(ref _refreshSignal);
        if (signal != null && !signal.Task.IsCompleted)
            return signal;

        var newSignal = new TaskCompletionSource<bool>();
        var old = Interlocked.CompareExchange(ref _refreshSignal, newSignal, signal);
        return old ?? newSignal;
    }

    /// <summary>
    /// Остановка всех потоков при завершении сервиса.
    /// </summary>
    private async Task StopAllStreamsAsync()
    {
        List<int> allIds;
        lock (_lock)
        {
            allIds = _streams.Keys.ToList();
        }

        foreach (var id in allIds)
        {
            await StopCameraStreamAsync(id);
        }

        _logger.LogInformation("Все потоки камер остановлены");
    }
}
