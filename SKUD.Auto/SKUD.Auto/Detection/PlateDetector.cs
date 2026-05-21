using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace SKUD.Auto.Detection
{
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
    /// Детектор номерных знаков на основе YOLO (ONNX).
    /// Модель: anpr.onnx (YOLOv11)
    /// </summary>
    public class PlateDetector : IPlateDetector, IDisposable
    {
        private readonly InferenceSession _session;
        private readonly string _modelPath;
        private const int InputWidth = 640;
        private const int InputHeight = 640;
        private const float ConfidenceThreshold = 0.15f;

        public PlateDetector(string modelPath = "models/anpr.onnx")
        {
            _modelPath = Path.GetFullPath(modelPath);
            if (!File.Exists(_modelPath))
                throw new FileNotFoundException($"Модель детектора не найдена: {_modelPath}");

            _session = new InferenceSession(_modelPath);
        }

        public IEnumerable<PlateDetectionResult> Detect(byte[] imageData)
        {
            using var image = Image.Load<Rgba32>(imageData);

            // Препроцессинг: ресайз + нормализация
            var (input, ratioX, ratioY) = PreprocessImage(image);

            // Запуск инференса
            var inputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor("images", input)
            };

            using var results = _session.Run(inputs);

            // Парсим выход YOLO
            var output = results.First().AsTensor<float>();
            return ParseYoloOutput(output, ratioX, ratioY, image.Width, image.Height);
        }

        private (Tensor<float> tensor, float ratioX, float ratioY) PreprocessImage(Image<Rgba32> image)
        {
            int originalW = image.Width;
            int originalH = image.Height;

            // Letterbox resize
            float ratio = Math.Min((float)InputWidth / originalW, (float)InputHeight / originalH);
            int newW = (int)(originalW * ratio);
            int newH = (int)(originalH * ratio);
            int padW = (InputWidth - newW) / 2;
            int padH = (InputHeight - newH) / 2;

            image.Mutate(ctx =>
            {
                ctx.Resize(newW, newH);
                ctx.Pad(InputWidth, InputHeight, Color.Black);
            });

            // Конверт в тензор [1, 3, 640, 640]
            var tensor = new DenseTensor<float>(new[] { 1, 3, InputHeight, InputWidth });
            image.ProcessPixelRows(accessor =>
            {
                for (int y = 0; y < InputHeight; y++)
                {
                    var row = accessor.GetRowSpan(y);
                    for (int x = 0; x < InputWidth; x++)
                    {
                        tensor[0, 0, y, x] = row[x].R / 255f;
                        tensor[0, 1, y, x] = row[x].G / 255f;
                        tensor[0, 2, y, x] = row[x].B / 255f;
                    }
                }
            });

            float ratioX = (float)originalW / newW;
            float ratioY = (float)originalH / newH;

            return (tensor, ratioX, ratioY);
        }

        private IEnumerable<PlateDetectionResult> ParseYoloOutput(
            Tensor<float> output, float ratioX, float ratioY, int origW, int origH)
        {
            // YOLOv11 output shape: [1, 84, 8400] — 84 = 4 (bbox) + 80 (COCO classes)
            var dimensions = output.Dimensions;
            int rows = dimensions[1]; // 84
            int cols = dimensions[2]; // 8400

            var results = new List<PlateDetectionResult>();

            for (int i = 0; i < cols; i++)
            {
                float confidence = output[0, 4, i]; // Уверенность для класса 0 (plate)

                if (confidence < ConfidenceThreshold)
                    continue;

                float cx = output[0, 0, i];
                float cy = output[0, 1, i];
                float w = output[0, 2, i];
                float h = output[0, 3, i];

                float x = (cx - w / 2f) * ratioX;
                float y = (cy - h / 2f) * ratioY;
                float boxW = w * ratioX;
                float boxH = h * ratioY;

                results.Add(new PlateDetectionResult
                {
                    X = (int)Math.Max(0, x),
                    Y = (int)Math.Max(0, y),
                    Width = (int)Math.Min(boxW, origW - x),
                    Height = (int)Math.Min(boxH, origH - y),
                    Confidence = confidence
                });
            }

            // NMS (Non-Maximum Suppression)
            return NonMaxSuppression(results);
        }

        private static IEnumerable<PlateDetectionResult> NonMaxSuppression(
            List<PlateDetectionResult> detections, float iouThreshold = 0.5f)
        {
            if (detections.Count == 0)
                return detections;

            var sorted = detections
                .OrderByDescending(d => d.Confidence)
                .ToList();

            var result = new List<PlateDetectionResult>();

            while (sorted.Count > 0)
            {
                var best = sorted[0];
                result.Add(best);
                sorted.RemoveAt(0);

                sorted.RemoveAll(d => CalculateIoU(best, d) > iouThreshold);
            }

            return result;
        }

        private static float CalculateIoU(PlateDetectionResult a, PlateDetectionResult b)
        {
            int x1 = Math.Max(a.X, b.X);
            int y1 = Math.Max(a.Y, b.Y);
            int x2 = Math.Min(a.X + a.Width, b.X + b.Width);
            int y2 = Math.Min(a.Y + a.Height, b.Y + b.Height);

            int intersection = Math.Max(0, x2 - x1) * Math.Max(0, y2 - y1);
            int union = a.Width * a.Height + b.Width * b.Height - intersection;

            return union == 0 ? 0 : (float)intersection / union;
        }

        public void Dispose()
        {
            _session?.Dispose();
        }
    }
}
