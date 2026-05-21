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
/// </summary>
public class DetectionPipelineService
{
    private readonly IPlateDetector _detector;
    private readonly IPlateRecognizer _recognizer;
    private readonly GateControllerFactory _gateFactory;
    private readonly ApplicationDbContext _dbContext;
    private readonly ILogger<DetectionPipelineService> _logger;

    public DetectionPipelineService(
        IPlateDetector detector,
        IPlateRecognizer recognizer,
        GateControllerFactory gateFactory,
        ApplicationDbContext dbContext,
        ILogger<DetectionPipelineService> logger)
    {
        _detector = detector;
        _recognizer = recognizer;
        _gateFactory = gateFactory;
        _dbContext = dbContext;
        _logger = logger;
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
        // 1. Детекция номеров
        var plates = _detector.Detect(imageData).ToList();
        if (plates.Count == 0)
            return new DetectionFrameResult();

        // 2. Берём номер с наибольшей уверенностью
        var bestPlate = plates.OrderByDescending(p => p.Confidence).First();
        var crop = CropPlate(imageData, bestPlate);
        var recognitionResult = _recognizer.Recognize(crop);

        var plateNumber = recognitionResult.Number?.ToUpperInvariant().Trim();

        if (string.IsNullOrEmpty(plateNumber))
        {
            return new DetectionFrameResult
            {
                DetectionConfidence = bestPlate.Confidence
            };
        }

        _logger.LogInformation(
            "Распознан номер: {Number} (det: {DetConf:P1}, rec: {RecConf:P1})",
            plateNumber, bestPlate.Confidence, recognitionResult.Confidence);

        // 3. Поиск ТС в БД по номеру
        var vehicle = await _dbContext.Vehicles
            .FirstOrDefaultAsync(v => v.LicensePlate == plateNumber, ct);

        if (vehicle == null)
        {
            _logger.LogWarning("Номер {Number} не найден в БД", plateNumber);

            await LogToJournalAsync(plateNumber, null, checkpointId, cameraId,
                AccessDecision.Denied, "Транспортное средство не найдено в базе");

            return new DetectionFrameResult
            {
                PlateNumber = plateNumber,
                DetectionConfidence = bestPlate.Confidence,
                RecognitionConfidence = recognitionResult.Confidence,
                IsAllowed = false,
                DenyReason = "Номер не найден в базе"
            };
        }

        // 4. Проверка прав доступа
        var accessResult = await CheckAccessAsync(vehicle.Id, checkpointId, ct);

        if (!accessResult.Allowed)
        {
            _logger.LogWarning(
                "Доступ запрещён для номера {Number} (ТС #{VehicleId}): {Reason}",
                plateNumber, vehicle.Id, accessResult.Reason);

            await LogToJournalAsync(plateNumber, vehicle.Id, checkpointId, cameraId,
                AccessDecision.Denied, accessResult.Reason);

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

        // 5. Открытие шлагбаума
        try
        {
            var controller = _gateFactory.GetController(gateControllerName);
            await controller.OpenGateAsync(relayId, ct);

            _logger.LogInformation(
                "Доступ разрешён: {Number} → шлагбаум открыт (контроллер: {Controller}, реле: {RelayId})",
                plateNumber, gateControllerName, relayId);

            await LogToJournalAsync(plateNumber, vehicle.Id, checkpointId, cameraId,
                AccessDecision.Granted, "Доступ разрешён");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Ошибка открытия шлагбаума для {Number} (контроллер: {Controller})",
                plateNumber, gateControllerName);

            await LogToJournalAsync(plateNumber, vehicle.Id, checkpointId, cameraId,
                AccessDecision.Error, $"Ошибка шлагбаума: {ex.Message}");
        }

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
    /// Вырезать область номерного знака из кадра.
    /// </summary>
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
        var today = now.DayOfWeek.ToString();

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

            // Проверка дней недели
            if (!string.IsNullOrEmpty(rule.DaysOfWeek))
            {
                var days = rule.DaysOfWeek.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (Array.IndexOf(days, today) < 0)
                    continue;
            }

            // Проверка типа доступа
            if (rule.AccessType != AccessType.Both && rule.AccessType != AccessType.Entry)
                continue;

            // Все проверки пройдены
            return new AccessCheckResult { Allowed = true };
        }

        return new AccessCheckResult { Allowed = false, Reason = "Нет подходящего правила доступа (время/день/срок действия)" };
    }

    /// <summary>
    /// Запись события в журнал.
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
            _dbContext.JournalEntries.Add(new JournalEntry
            {
                Timestamp = DateTime.UtcNow,
                LicensePlate = plateNumber,
                RecognizedPlate = plateNumber,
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
