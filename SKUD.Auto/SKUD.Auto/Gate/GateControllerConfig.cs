namespace SKUD.Auto.Gate;

/// <summary>
/// Конфигурация одного контроллера шлагбаума.
/// </summary>
public class GateControllerConfig
{
    /// <summary>
    /// Тип контроллера: Ethernet, Serial, Simulated.
    /// </summary>
    public string Type { get; set; } = "Simulated";

    // ─── Ethernet ──────────────────────────────────────────────

    /// <summary>
    /// Базовый URL Ethernet-реле (например, http://192.168.1.100).
    /// </summary>
    public string? BaseUrl { get; set; }

    /// <summary>
    /// Команда открытия. {id} заменяется на номер канала реле.
    /// </summary>
    public string OpenCommand { get; set; } = "";

    /// <summary>
    /// Команда закрытия. {id} заменяется на номер канала реле.
    /// </summary>
    public string CloseCommand { get; set; } = "";

    /// <summary>
    /// Длительность импульса в мс (реле замыкается на это время, потом размыкается).
    /// </summary>
    public int PulseDurationMs { get; set; } = 500;

    // ─── Serial (COM-порт) ─────────────────────────────────────

    /// <summary>
    /// Имя COM-порта (например, COM3).
    /// </summary>
    public string? PortName { get; set; }

    /// <summary>
    /// Скорость порта.
    /// </summary>
    public int BaudRate { get; set; } = 9600;
}

/// <summary>
/// Корневая секция конфигурации — словарь именованных контроллеров.
/// </summary>
public class GateControllersOptions
{
    public const string SectionName = "GateControllers";

    public Dictionary<string, GateControllerConfig> Controllers { get; set; } = new();
}
