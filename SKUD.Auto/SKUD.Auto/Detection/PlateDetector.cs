using System;
using System.Collections.Generic;

namespace SKUD.Auto.Detection
{
	public struct PlateDetectionResult
	{
		public int X, Y, Width, Height;
		public float Confidence;
	}

	public interface IPlateDetector
	{
		public IEnumerable<PlateDetectionResult> Detect(byte[] imageData);
	}

	public class PlateDetector : IPlateDetector
	{
		public PlateDetector(string modelPath = "models/anpr/best.onnx")
		{
			// TODO: Реализовать детектор номеров
		}

		public IEnumerable<PlateDetectionResult> Detect(byte[] imageData)
		{
			// TODO: Реализовать детекцию номеров
			yield break;
		}
	}
}