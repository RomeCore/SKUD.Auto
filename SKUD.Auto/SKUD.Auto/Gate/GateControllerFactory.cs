using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace SKUD.Auto.Gate;

/// <summary>
/// Фабрика для создания и получения контроллеров шлагбаумов по имени.
/// Контроллеры регистрируются как Singleton и живут всё время работы приложения.
/// </summary>
public class GateControllerFactory
{
    private readonly Dictionary<string, IGateController> _controllers;
    private readonly ILogger<GateControllerFactory> _logger;

    public GateControllerFactory(
        IOptions<GateControllersOptions> options,
        ILoggerFactory loggerFactory,
        ILogger<GateControllerFactory> logger)
    {
        _logger = logger;
        _controllers = new Dictionary<string, IGateController>(StringComparer.OrdinalIgnoreCase);

        foreach (var (name, config) in options.Value.Controllers)
        {
            _controllers[name] = CreateController(name, config, loggerFactory);
            _logger.LogInformation("Зарегистрирован контроллер шлагбаума '{Name}' (тип: {Type})",
                name, config.Type);
        }
    }

    /// <summary>
    /// Получить контроллер по имени.
    /// </summary>
    public IGateController GetController(string name)
    {
        if (_controllers.TryGetValue(name, out var controller))
            return controller;

        // Если не найден — берём первый доступный, или возвращаем симуляцию
        if (_controllers.Count > 0)
        {
            var fallback = _controllers.Values.First();
            _logger.LogWarning("Контроллер '{Name}' не найден, использую '{Fallback}'",
                name, fallback.Name);
            return fallback;
        }

        throw new KeyNotFoundException($"Контроллер шлагбаума '{name}' не найден в конфигурации.");
    }

    /// <summary>
    /// Получить все зарегистрированные контроллеры.
    /// </summary>
    public IReadOnlyDictionary<string, IGateController> GetAll() => _controllers;

    private static IGateController CreateController(
        string name,
        GateControllerConfig config,
        ILoggerFactory loggerFactory)
    {
        return config.Type.ToLowerInvariant() switch
        {
            "ethernet" => new EthernetGateController(
                name, config,
                loggerFactory.CreateLogger<EthernetGateController>()),

            "serial" => new SerialGateController(
                name, config,
                loggerFactory.CreateLogger<SerialGateController>()),

            "gpio" => new GpioGateController(
                name, config,
                loggerFactory.CreateLogger<GpioGateController>()),


            "simulated" => new SimulatedGateController(
                name,
                loggerFactory.CreateLogger<SimulatedGateController>()),

            _ => throw new ArgumentException(
                $"Неизвестный тип контроллера шлагбаума: '{config.Type}'. " +
                "Допустимые: Ethernet, Serial, Simulated")
        };
    }
}
