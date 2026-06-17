using Compunet.YoloSharp;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace SKUD.Auto.Detection;

/// <summary>
/// Результат детекции номерного знака на изображении.
/// </summary>
public struct PlateDetectionResult
{
    public int X, Y, Width, Height;
    public float Confidence;
}

/// <summary>
/// Интерфейс детектора номерных знаков.
/// </summary>
public interface IPlateDetector
{
    IEnumerable<PlateDetectionResult> Detect(byte[] imageData);
}

/// <summary>
/// Детектор номерных знаков на основе YOLO (ONNX) через YoloSharp.
/// Модель: anpr.onnx (YOLOv11, 1 класс — license plates).
/// YoloSharp корректно обрабатывает препроцессинг, инференс и NMS,
/// устраняя проблемы ручного парсинга выходного тензора.
/// </summary>
public class PlateDetector : IPlateDetector, IDisposable
{
    private readonly YoloPredictor _predictor;
    private readonly string _modelPath;

    public PlateDetector(string modelPath = "models/anpr.onnx")
    {
        _modelPath = Path.GetFullPath(modelPath);
        if (!File.Exists(_modelPath))
            throw new FileNotFoundException($"Модель детектора не найдена: {_modelPath}");

        // YoloPredictor автоматически определяет версию YOLO, количество классов,
        // формат выхода и выполняет препроцессинг + NMS.
        _predictor = new YoloPredictor(_modelPath, new YoloPredictorOptions
        {
        });
    }

    public IEnumerable<PlateDetectionResult> Detect(byte[] imageData)
    {
        using var image = Image.Load<Rgba32>(imageData);

        // YoloSharp выполняет: ресайз, нормализацию, инференс, парсинг выхода, NMS
        var result = _predictor.Detect(image);

        // YoloResult<Detection> — перечисляемая коллекция; каждая Detection имеет Bounds, Confidence, Name
        foreach (var detection in result)
        {
            yield return new PlateDetectionResult
            {
                X = detection.Bounds.X,
                Y = detection.Bounds.Y,
                Width = detection.Bounds.Width,
                Height = detection.Bounds.Height,
                Confidence = detection.Confidence
            };
        }
    }

    public void Dispose()
    {
        _predictor?.Dispose();
    }
}
