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
    /// Результат распознавания номерного знака.
    /// </summary>
    public struct PlateRecognitionResult
    {
        public string Number;
        public float Confidence;
    }

    /// <summary>
    /// Интерфейс распознавателя номеров.
    /// </summary>
    public interface IPlateRecognizer
    {
        PlateRecognitionResult Recognize(byte[] imageData);
    }

    /// <summary>
    /// Распознаватель текста с номерных знаков на основе CRNN (ONNX).
    /// Модель: ocr.onnx (CRNN + CTC)
    /// </summary>
    public class PlateRecognizer : IPlateRecognizer, IDisposable
    {
        private readonly InferenceSession _session;
        private readonly string _modelPath;
        private const int ImgHeight = 32;
        private const int ImgWidth = 128;

        // Символы для распознавания (должны совпадать с Config.CHARS из Python)
        private static readonly string Chars = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";

        public PlateRecognizer(string modelPath = "models/ocr.onnx")
        {
            _modelPath = Path.GetFullPath(modelPath);
            if (!File.Exists(_modelPath))
                throw new FileNotFoundException($"Модель OCR не найдена: {_modelPath}");

            _session = new InferenceSession(_modelPath);
        }

        public PlateRecognitionResult Recognize(byte[] imageData)
        {
            using var image = Image.Load<Rgba32>(imageData);

            // Препроцессинг
            var input = PreprocessImage(image);

            // Инференс
            var inputs = new List<NamedOnnxValue>
            {
                NamedOnnxValue.CreateFromTensor("input", input)
            };

            using var results = _session.Run(inputs);
            var output = results.First().AsTensor<float>();

            // Декодирование CTC
            string text = DecodeOutput(output);
            float confidence = CalculateConfidence(output);

            return new PlateRecognitionResult
            {
                Number = text,
                Confidence = confidence
            };
        }

        private Tensor<float> PreprocessImage(Image<Rgba32> image)
        {
            // Конверт в grayscale и ресайз
            image.Mutate(ctx =>
            {
                ctx.Grayscale();
                ctx.Resize(ImgWidth, ImgHeight);
            });

            // [1, 1, 32, 128]
            var tensor = new DenseTensor<float>(new[] { 1, 1, ImgHeight, ImgWidth });

            image.ProcessPixelRows(accessor =>
            {
                for (int y = 0; y < ImgHeight; y++)
                {
                    var row = accessor.GetRowSpan(y);
                    for (int x = 0; x < ImgWidth; x++)
                    {
                        // Normalize: (pixel / 255 - 0.5) / 0.5
                        tensor[0, 0, y, x] = (row[x].R / 255f - 0.5f) / 0.5f;
                    }
                }
            });

            return tensor;
        }

        private string DecodeOutput(Tensor<float> output)
        {
            // output shape: [1, seq_len, num_classes]
            var dims = output.Dimensions;
            int seqLen = dims[1];
            int numClasses = dims[2];

            var result = new List<char>();
            int prevCharIdx = -1;

            for (int t = 0; t < seqLen; t++)
            {
                // Argmax по классам
                int maxIdx = 0;
                float maxVal = float.MinValue;

                for (int c = 0; c < numClasses; c++)
                {
                    float val = output[0, t, c];
                    if (val > maxVal)
                    {
                        maxVal = val;
                        maxIdx = c;
                    }
                }

                // 0 = CTC blank, пропускаем
                if (maxIdx == 0)
                {
                    prevCharIdx = -1;
                    continue;
                }

                // Удаляем повторения (collapse repeated)
                if (maxIdx != prevCharIdx)
                {
                    int charIdx = maxIdx - 1; // -1 потому что 0 = blank
                    if (charIdx >= 0 && charIdx < Chars.Length)
                    {
                        result.Add(Chars[charIdx]);
                    }
                }

                prevCharIdx = maxIdx;
            }

            return new string(result.ToArray());
        }

        private float CalculateConfidence(Tensor<float> output)
        {
            var dims = output.Dimensions;
            int seqLen = dims[1];
            int numClasses = dims[2];

            float totalProb = 0;
            int count = 0;

            for (int t = 0; t < seqLen; t++)
            {
                float maxVal = float.MinValue;
                float sumExp = 0;

                for (int c = 0; c < numClasses; c++)
                {
                    float val = output[0, t, c];
                    float expVal = (float)Math.Exp(val);
                    sumExp += expVal;

                    if (val > maxVal)
                        maxVal = val;
                }

                float prob = (float)Math.Exp(maxVal) / sumExp;
                totalProb += prob;
                count++;
            }

            return count > 0 ? totalProb / count : 0f;
        }

        public void Dispose()
        {
            _session?.Dispose();
        }
    }
}
