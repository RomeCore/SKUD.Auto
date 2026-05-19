using System;

namespace SKUD.Auto.Detection
{
	public struct PlateRecognitionResult
	{
		public string Number;
		public float Confidence;
	}

	public interface IPlateRecognizer
	{
		public PlateRecognitionResult Recognize(byte[] imageData);
	}

	public class PlateRecognizer : IPlateRecognizer
	{
		public PlateRecognizer(string engineDataPath = "/tesseract")
		{
			// TODO: Реализовать распознаватель номеров
		}

		public PlateRecognitionResult Recognize(byte[] imageData)
		{
			// TODO: Реализовать распознавание номеров
			return new PlateRecognitionResult { Number = "", Confidence = 0f };
		}
	}
}