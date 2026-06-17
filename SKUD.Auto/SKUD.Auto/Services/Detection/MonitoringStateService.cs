using System.Collections.Concurrent;

namespace SKUD.Auto.Services.Detection;

/// <summary>
/// Синглтон-сервис для передачи результатов детекции из пайплайна в UI мониторинга.
/// Пайплайн пишет сюда после каждого обработанного кадра, UI читает по таймеру.
/// Ключ — cameraId, значение — последнее состояние камеры.
/// </summary>
public class MonitoringStateService
{
    private readonly ConcurrentDictionary<int, MonitoringCameraState> _cameraStates = new();

    /// <summary>
    /// Обновить состояние для конкретной камеры.
    /// </summary>
    public void UpdateState(int cameraId, MonitoringCameraState state)
    {
        _cameraStates[cameraId] = state;
    }

    /// <summary>
    /// Получить последнее состояние камеры.
    /// </summary>
    public MonitoringCameraState? GetState(int cameraId)
    {
        return _cameraStates.TryGetValue(cameraId, out var state) ? state : null;
    }

    /// <summary>
    /// Получить состояния всех камер.
    /// </summary>
    public IReadOnlyDictionary<int, MonitoringCameraState> GetAllStates()
    {
        return _cameraStates;
    }

    /// <summary>
    /// Сохранить JPEG-кадр с камеры для UI (уже сжатый).
    /// </summary>
    public void StoreFrame(int cameraId, byte[] jpegData)
    {
        var state = _cameraStates.GetOrAdd(cameraId, _ => new MonitoringCameraState
        {
            CameraId = cameraId
        });
        state.LatestFrame = jpegData;
        state.Timestamp = DateTime.UtcNow;
    }

    /// <summary>
    /// Получить сырой кадр камеры.
    /// </summary>
    public byte[]? GetFrame(int cameraId)
    {
        return _cameraStates.TryGetValue(cameraId, out var state) ? state.LatestFrame : null;
    }

    /// <summary>
    /// Сбросить данные распознавания (номер уехал), но сохранить кадр.
    /// </summary>
    public void ClearDetection(int cameraId)
    {
        if (_cameraStates.TryGetValue(cameraId, out var state))
        {
            state.PlateNumber = null;
            state.DetectionConfidence = 0;
            state.RecognitionConfidence = 0;
            state.IsAllowed = false;
            state.DenyReason = null;
            state.VehicleDescription = null;
            state.OwnerName = null;
            state.GateOpened = false;
            state.GateError = null;
        }
    }

    /// <summary>
    /// Очистить состояние камеры.
    /// </summary>
    public void ClearState(int cameraId)
    {
        _cameraStates.TryRemove(cameraId, out _);
    }
}

/// <summary>
/// Снимок состояния одной камеры для UI мониторинга.
/// </summary>
public class MonitoringCameraState
{
    public int CameraId { get; set; }
    public string CameraName { get; set; } = "";
    public string CheckpointName { get; set; } = "";
    public string? PlateNumber { get; set; }
    
    /// <summary>
    /// Последний кадр с камеры в формате JPEG.
    /// </summary>
    public byte[]? LatestFrame { get; set; }
    public float DetectionConfidence { get; set; }
    public float RecognitionConfidence { get; set; }
    public bool IsAllowed { get; set; }
    public string? DenyReason { get; set; }
    public string? VehicleDescription { get; set; }
    public string? OwnerName { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public bool GateOpened { get; set; }
    public string? GateError { get; set; }
}
