using Microsoft.Extensions.Logging;

namespace SKUD.Auto.Gate;

/// <summary>
/// Симуляция контроллера шлагбаума. Просто пишет в лог.
/// </summary>
public class SimulatedGateController : IGateController
{
    private readonly ILogger<SimulatedGateController> _logger;

    public string Name { get; }

    public SimulatedGateController(string name, ILogger<SimulatedGateController> logger)
    {
        Name = name;
        _logger = logger;
    }

    public Task OpenGateAsync(int relayId, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "[{Controller}] ⛔ СИМУЛЯЦИЯ: открытие шлагбаума (реле #{RelayId})",
            Name, relayId);

        return Task.CompletedTask;
    }

    public Task CloseGateAsync(int relayId, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "[{Controller}] ⛔ СИМУЛЯЦИЯ: закрытие шлагбаума (реле #{RelayId})",
            Name, relayId);

        return Task.CompletedTask;
    }

    public Task<bool> HealthCheckAsync(CancellationToken ct = default)
        => Task.FromResult(true);
}
