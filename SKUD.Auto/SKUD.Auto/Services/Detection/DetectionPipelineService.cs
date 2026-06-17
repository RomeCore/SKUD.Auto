using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SKUD.Auto.Data;
using SKUD.Auto.Data.Models;
using SKUD.Auto.Detection;
using SKUD.Auto.Gate;

namespace SKUD.Auto.Services.Detection;

/// <summary>
/// Результат обработки одного кадра детекции.
/// </summary>
public record DetectionFrameResult
{
    public string? PlateNumber { get; init; }
    public float DetectionConfidence { get; init; }
    public float RecognitionConfidence { get; init; }
    public bool IsAllowed { get; init; }
    public string? DenyReason { get; init; }
    public int? VehicleId { get; init; }
}

/// <summary>
/// Результат проверки прав доступа.
/// </summary>
public class AccessCheckResult
{
    public bool Allowed { get; set; }
    public string? Reason { get; set; }
}

/// <summary>
/// Пайплайн обработки видеокадра: детекция номера, распознавание, проверка прав через БД, открытие шлагбаума.
/// Включает нормализацию номеров, дедупликацию (не реагирует дважды на один номер за короткий промежуток).
/// </summary>
public class DetectionPipelineService
{
    private readonly IPlateDetector _detector;
    private readonly IPlateRecognizer _recognizer;
    private readonly GateControllerFactory _gateFactory;
    private readonly ApplicationDbContext _dbContext;
    private readonly MonitoringStateService _monitoringState;
    private readonly ILogger<DetectionPipelineService> _logger;

    // ─── Дедупликация: не реагировать дважды на один номер с одной камеры ───
    // Ключ — cameraId, значение — (последний номер, время обработки)
    private static readonly ConcurrentDictionary<int, (string Plate, DateTime Timestamp)> _lastPlatePerCamera = new();

    // Время, в течение которого повторный номер с той же камеры игнорируется
    private static readonly TimeSpan DedupWindow = TimeSpan.FromSeconds(30);

    // ─── Нормализация номеров ───
    // Кириллические буквы, визуально похожие на латиницу (стандарт российских номеров)
    private static readonly Dictionary<char, char> CyrillicToLatinMap = new()
    {
        { 'А', 'A' }, { 'В', 'B' }, { 'Е', 'E' }, { 'К', 'K' },
        { 'М', 'M' }, { 'Н', 'H' }, { 'О', 'O' }, { 'Р', 'P' },
        { 'С', 'C' }, { 'Т', 'T' }, { 'У', 'Y' }, { 'Х', 'X' },
        { 'а', 'A' }, { 'в', 'B' }, { 'е', 'E' }, { 'к', 'K' },
        { 'м', 'M' }, { 'н', 'H' }, { 'о', 'O' }, { 'р', 'P' },
        { 'с', 'C' }, { 'т', 'T' }, { 'у', 'Y' }, { 'х', 'X' },
    };

    // Только буквы (A-Z) и цифры (0-9)
    private static readonly Regex AlphanumericOnly = new(@"[^A-Z0-9]", RegexOptions.Compiled);

    public DetectionPipelineService(
        IPlateDetector detector,
        IPlateRecognizer recognizer,
        GateControllerFactory gateFactory,
        ApplicationDbContext dbContext,
        MonitoringStateService monitoringState,
        ILogger<DetectionPipelineService> logger)
    {
        _detector = detector;
        _recognizer = recognizer;
        _gateFactory = gateFactory;
        _dbContext = dbContext;
        _monitoringState = monitoringState;
        _logger = logger;
    }

    /// <summary>
    /// Нормализует номерной знак: UPPERCASE, кириллица → латиница, только буквы и цифры.
    /// Пример: "а123вс 177" → "A123BC177"
    /// </summary>
    public static string NormalizePlate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        // 1. Верхний регистр
        var normalized = raw.ToUpperInvariant().Trim();

        // 2. Кириллица → латиница
        var chars = normalized.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            if (CyrillicToLatinMap.TryGetValue(chars[i], out var latin))
                chars[i] = latin;
        }
        normalized = new string(chars);

        // 3. Удаляем всё, кроме A-Z и 0-9
        normalized = AlphanumericOnly.Replace(normalized, "");

        return normalized;
    }

    /// <summary>
    /// Обработать кадр с камеры: детекция, распознавание, проверка прав, шлагбаум, журнал.
    /// </summary>
    public async Task<DetectionFrameResult> ProcessFrameAsync(
        byte[] imageData,
        int checkpointId,
        int? cameraId,
        string gateControllerName,
        int relayId,
        CancellationToken ct = default)
    {
        var pipelineStart = Stopwatch.GetTimestamp();

        // 0. Конвертируем BMP → JPEG и сохраняем для UI мониторинга (один раз, не на каждый HTTP-запрос)
        if (cameraId.HasValue)
        {
            try
            {
                using var img = Image.Load<Rgba32>(imageData);
                using var ms = new MemoryStream();
                img.Save(ms, new SixLabors.ImageSharp.Formats.Jpeg.JpegEncoder { Quality = 55 });
                _monitoringState.StoreFrame(cameraId.Value, ms.ToArray());
            }
            catch
            {
                _monitoringState.StoreFrame(cameraId.Value, imageData);
            }
        }

        // 1. Детекция номеров
        var detStart = Stopwatch.GetTimestamp();
        var plates = _detector.Detect(imageData).ToList();
        var detMs = Stopwatch.GetElapsedTime(detStart).TotalMilliseconds;

        if (plates.Count == 0)
        {
            // Сбрасываем номер в мониторинге — машина уехала
            if (cameraId.HasValue)
                _monitoringState.ClearDetection(cameraId.Value);
            return new DetectionFrameResult();
        }

        // 2. Берём номер с наибольшей уверенностью + OCR
        var bestPlate = plates.OrderByDescending(p => p.Confidence).First();
        var crop = CropPlate(imageData, bestPlate);

        var ocrStart = Stopwatch.GetTimestamp();
        var recognitionResult = _recognizer.Recognize(crop);
        var ocrMs = Stopwatch.GetElapsedTime(ocrStart).TotalMilliseconds;

        // 3. Нормализация
        var plateNumber = NormalizePlate(recognitionResult.Number);

        if (string.IsNullOrEmpty(plateNumber))
        {
            return new DetectionFrameResult
            {
                DetectionConfidence = bestPlate.Confidence
            };
        }

        // 4. Дедупликация: не реагировать на тот же номер с той же камеры в течение DedupWindow
        if (cameraId.HasValue)
        {
            var now = DateTime.UtcNow;
            if (_lastPlatePerCamera.TryGetValue(cameraId.Value, out var lastEntry))
            {
                if (string.Equals(lastEntry.Plate, plateNumber, StringComparison.Ordinal) &&
                    now - lastEntry.Timestamp < DedupWindow)
                {
                    // Тот же номер, та же камера, ещё не прошло 30 секунд — пропускаем
                    _logger.LogDebug(
                        "Дедупликация: номер {Number} с камеры #{CameraId} пропущен (последний раз {Seconds} сек назад)",
                        plateNumber, cameraId, (now - lastEntry.Timestamp).TotalSeconds.ToString("F1"));
                    return new DetectionFrameResult
                    {
                        PlateNumber = plateNumber,
                        DetectionConfidence = bestPlate.Confidence,
                        RecognitionConfidence = recognitionResult.Confidence,
                        IsAllowed = true // не блокируем, просто молча пропускаем
                    };
                }
            }

            // Обновляем запись
            _lastPlatePerCamera[cameraId.Value] = (plateNumber, now);
        }

        _logger.LogInformation(
            "Распознан номер: {Number} (det: {DetConf:P1}, rec: {RecConf:P1})",
            plateNumber, bestPlate.Confidence, recognitionResult.Confidence);

        // 5. Поиск ТС в БД по нормализованному номеру
        var vehicle = await _dbContext.Vehicles
            .FirstOrDefaultAsync(v => v.LicensePlate == plateNumber, ct);

        if (vehicle == null)
        {
            _logger.LogWarning("Номер {Number} не найден в БД", plateNumber);

            await LogToJournalAsync(plateNumber, null, checkpointId, cameraId,
                AccessDecision.Denied, "Транспортное средство не найдено в базе");

            PushToMonitoring(cameraId, plateNumber, bestPlate.Confidence,
                recognitionResult.Confidence, false, "Номер не найден в базе");

            return new DetectionFrameResult
            {
                PlateNumber = plateNumber,
                DetectionConfidence = bestPlate.Confidence,
                RecognitionConfidence = recognitionResult.Confidence,
                IsAllowed = false,
                DenyReason = "Номер не найден в базе"
            };
        }

        // 6. Проверка прав доступа
        var accessResult = await CheckAccessAsync(vehicle.Id, checkpointId, ct);

        if (!accessResult.Allowed)
        {
            _logger.LogWarning(
                "Доступ запрещён для номера {Number} (ТС #{VehicleId}): {Reason}",
                plateNumber, vehicle.Id, accessResult.Reason);

            await LogToJournalAsync(plateNumber, vehicle.Id, checkpointId, cameraId,
                AccessDecision.Denied, accessResult.Reason);

            PushToMonitoring(cameraId, plateNumber, bestPlate.Confidence,
                recognitionResult.Confidence, false, accessResult.Reason,
                vehicle);

            return new DetectionFrameResult
            {
                PlateNumber = plateNumber,
                DetectionConfidence = bestPlate.Confidence,
                RecognitionConfidence = recognitionResult.Confidence,
                IsAllowed = false,
                DenyReason = accessResult.Reason,
                VehicleId = vehicle.Id
            };
        }

        // 7. Открытие шлагбаума
        try
        {
            var controller = _gateFactory.GetController(gateControllerName);
            await controller.OpenGateAsync(relayId, ct);

            _logger.LogInformation(
                "Доступ разрешён: {Number} → шлагбаум открыт (контроллер: {Controller}, реле: {RelayId})",
                plateNumber, gateControllerName, relayId);

            await LogToJournalAsync(plateNumber, vehicle.Id, checkpointId, cameraId,
                AccessDecision.Granted, "Доступ разрешён");

            PushToMonitoring(cameraId, plateNumber, bestPlate.Confidence,
                recognitionResult.Confidence, true, null, vehicle,
                gateOpened: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Ошибка открытия шлагбаума для {Number} (контроллер: {Controller})",
                plateNumber, gateControllerName);

            await LogToJournalAsync(plateNumber, vehicle.Id, checkpointId, cameraId,
                AccessDecision.Error, $"Ошибка шлагбаума: {ex.Message}");

            PushToMonitoring(cameraId, plateNumber, bestPlate.Confidence,
                recognitionResult.Confidence, true, $"Ошибка шлагбаума: {ex.Message}",
                vehicle, gateError: $"Ошибка шлагбаума: {ex.Message}");
        }

        PushToMonitoring(cameraId, plateNumber, bestPlate.Confidence,
            recognitionResult.Confidence, true, null, vehicle);

        var totalMs = Stopwatch.GetElapsedTime(pipelineStart).TotalMilliseconds;
        _logger.LogInformation(
            "[Pipeline] #{CameraId} номер={Number} | det={DetMs:F0}ms ocr={OcrMs:F0}ms total={TotalMs:F0}ms",
            cameraId, plateNumber, detMs, ocrMs, totalMs);

        return new DetectionFrameResult
        {
            PlateNumber = plateNumber,
            DetectionConfidence = bestPlate.Confidence,
            RecognitionConfidence = recognitionResult.Confidence,
            IsAllowed = true,
            VehicleId = vehicle.Id
        };
    }


    /// <summary>
    /// Отправляет результат обработки кадра в MonitoringStateService для отображения в UI.
    /// </summary>
    private void PushToMonitoring(
        int? cameraId,
        string plateNumber,
        float detectionConfidence,
        float recognitionConfidence,
        bool isAllowed,
        string? denyReason,
        Data.Models.Vehicle? vehicle = null,
        bool gateOpened = false,
        string? gateError = null)
    {
        if (!cameraId.HasValue)
            return;

        _monitoringState.UpdateState(cameraId.Value, new MonitoringCameraState
        {
            CameraId = cameraId.Value,
            PlateNumber = plateNumber,
            DetectionConfidence = detectionConfidence,
            RecognitionConfidence = recognitionConfidence,
            IsAllowed = isAllowed,
            DenyReason = denyReason,
            VehicleDescription = vehicle?.FullDescription,
            OwnerName = vehicle?.Owner?.FullName,
            Timestamp = DateTime.UtcNow,
            GateOpened = gateOpened,
            GateError = gateError
        });
    }

    /// <summary>
    /// Вырезать область номерного знака из кадра.
    private static byte[] CropPlate(byte[] imageData, PlateDetectionResult plate)
    {
        using var image = Image.Load<Rgba32>(imageData);

        var rect = new Rectangle(plate.X, plate.Y, plate.Width, plate.Height);
        rect.Intersect(new Rectangle(0, 0, image.Width, image.Height));

        if (rect.Width <= 0 || rect.Height <= 0)
            return imageData;

        using var cropped = image.Clone(ctx => ctx.Crop(rect));

        using var ms = new MemoryStream();
        cropped.SaveAsPng(ms);
        return ms.ToArray();
    }

    /// <summary>
    /// Проверка прав доступа по правилам из БД.
    /// </summary>
    private async Task<AccessCheckResult> CheckAccessAsync(
        int vehicleId, int checkpointId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var todayEng = now.DayOfWeek.ToString();               // "Monday", "Tuesday", ...
        var todayRus = GetRussianDayName(now.DayOfWeek);       // "Понедельник", "Вторник", ...

        var rules = await _dbContext.AccessRules
            .Where(r => r.VehicleId == vehicleId
                     && r.CheckpointId == checkpointId
                     && r.IsActive)
            .ToListAsync(ct);

        if (rules.Count == 0)
            return new AccessCheckResult { Allowed = false, Reason = "Нет активных правил доступа для данного КПП" };

        // Проверяем каждое правило
        foreach (var rule in rules)
        {
            // Проверка срока действия
            if (rule.ValidFrom.HasValue && now < rule.ValidFrom.Value)
                continue;
            if (rule.ValidTo.HasValue && now > rule.ValidTo.Value)
                continue;

            // Проверка времени суток
            var time = now.TimeOfDay;
            if (rule.TimeFrom.HasValue && time < rule.TimeFrom.Value)
                continue;
            if (rule.TimeTo.HasValue && time > rule.TimeTo.Value)
                continue;

            // Проверка дней недели (поддержка ENG и RUS названий)
            if (!string.IsNullOrEmpty(rule.DaysOfWeek))
            {
                var days = rule.DaysOfWeek.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                bool dayMatches = false;
                foreach (var day in days)
                {
                    if (string.Equals(day, todayEng, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(day, todayRus, StringComparison.OrdinalIgnoreCase))
                    {
                        dayMatches = true;
                        break;
                    }
                }
                if (!dayMatches)
                    continue;
            }

            // Все проверки пройдены — доступ разрешён
            return new AccessCheckResult { Allowed = true };
        }

        return new AccessCheckResult { Allowed = false, Reason = "Нет подходящего правила доступа (время/день/срок действия)" };
    }

    /// <summary>
    /// Возвращает русское название дня недели.
    /// </summary>
    private static string GetRussianDayName(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday    => "Понедельник",
        DayOfWeek.Tuesday   => "Вторник",
        DayOfWeek.Wednesday => "Среда",
        DayOfWeek.Thursday  => "Четверг",
        DayOfWeek.Friday    => "Пятница",
        DayOfWeek.Saturday  => "Суббота",
        DayOfWeek.Sunday    => "Воскресенье",
        _ => day.ToString()
    };

    /// <summary>
    /// Запись события в журнал. Номер предварительно нормализуется.
    /// </summary>
    private async Task LogToJournalAsync(
        string plateNumber,
        int? vehicleId,
        int checkpointId,
        int? cameraId,
        AccessDecision decision,
        string? reason)
    {
        try
        {
            // Всегда сохраняем нормализованный номер
            var normalized = NormalizePlate(plateNumber);

            _dbContext.JournalEntries.Add(new JournalEntry
            {
                Timestamp = DateTime.UtcNow,
                LicensePlate = normalized,
                RecognizedPlate = normalized,
                Decision = decision,
                DecisionReason = reason,
                CheckpointId = checkpointId,
                CameraId = cameraId,
                VehicleId = vehicleId
            });

            await _dbContext.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка записи в журнал для номера {Number}", plateNumber);
        }
    }
}
