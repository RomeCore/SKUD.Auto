using Microsoft.AspNetCore.Mvc;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using SKUD.Auto.Services.Detection;

namespace SKUD.Auto.Controllers;

/// <summary>
/// Отдаёт последние кадры с камер в формате JPEG (сжатый) для страницы мониторинга.
/// Если кадр ещё не получен — генерирует заглушку.
/// </summary>
[ApiController]
[Route("api/camera")]
public class CameraFrameController : ControllerBase
{
    private readonly MonitoringStateService _monitoringState;
    private static byte[]? _placeholderBytes;

    public CameraFrameController(MonitoringStateService monitoringState)
    {
        _monitoringState = monitoringState;
    }

    /// <summary>
    /// GET /api/camera/{id}/frame — последний кадр с камеры (JPEG) или заглушка (PNG).
    /// </summary>
    [HttpGet("{id}/frame")]
    public IActionResult GetFrame(int id)
    {
        var frameData = _monitoringState.GetFrame(id);
        if (frameData != null && frameData.Length > 0)
        {
            // Кадр уже в JPEG — конвертация сделана в DetectionPipelineService
            return File(frameData, "image/jpeg");
        }

        return File(GetPlaceholder(), "image/png");
    }

    private static byte[] GetPlaceholder()
    {
        if (_placeholderBytes != null)
            return _placeholderBytes;

        using var img = new Image<Rgba32>(640, 480, new Rgba32(26, 26, 46));
        var cx = 320;
        var cy = 200;

        img.Mutate(ctx =>
        {
            var triangle = new PointF[]
            {
                new(cx - 18, cy - 28),
                new(cx - 18, cy + 28),
                new(cx + 32, cy)
            };
            ctx.FillPolygon(new Rgba32(70, 70, 70), triangle);
        });

        using var ms = new MemoryStream();
        img.Save(ms, new PngEncoder());
        _placeholderBytes = ms.ToArray();
        return _placeholderBytes;
    }
}
