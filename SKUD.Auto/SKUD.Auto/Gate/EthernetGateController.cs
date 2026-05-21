using System.Net.Http;
using Microsoft.Extensions.Logging;

namespace SKUD.Auto.Gate;

/// <summary>
/// Управление шлагбаумом через Ethernet-реле (HTTP-запросы).
/// </summary>
public class EthernetGateController : IGateController
{
    private readonly HttpClient _http;
    private readonly GateControllerConfig _config;
    private readonly ILogger<EthernetGateController> _logger;

    public string Name { get; }

    public EthernetGateController(
        string name,
        GateControllerConfig config,
        ILogger<EthernetGateController> logger)
    {
        Name = name;
        _config = config;
        _logger = logger;
        _http = new HttpClient
        {
            BaseAddress = new Uri(config.BaseUrl?.TrimEnd('/') ?? throw new ArgumentNullException(nameof(config.BaseUrl)))
        };
    }

    public async Task OpenGateAsync(int relayId, CancellationToken ct = default)
    {
        var url = _config.OpenCommand.Replace("{id}", relayId.ToString());
        _logger.LogInformation("[{Controller}] Открытие шлагбаума (реле #{RelayId}): {Url}",
            Name, relayId, url);

        // Включаем реле
        await _http.GetAsync(url, ct);

        // Ждём импульс
        await Task.Delay(_config.PulseDurationMs, ct);

        // Выключаем реле
        var closeUrl = _config.CloseCommand.Replace("{id}", relayId.ToString());
        await _http.GetAsync(closeUrl, ct);

        _logger.LogInformation("[{Controller}] Шлагбаум открыт (реле #{RelayId})", Name, relayId);
    }

    public async Task CloseGateAsync(int relayId, CancellationToken ct = default)
    {
        var closeUrl = _config.CloseCommand.Replace("{id}", relayId.ToString());
        _logger.LogInformation("[{Controller}] Закрытие шлагбаума (реле #{RelayId}): {Url}",
            Name, relayId, closeUrl);

        await _http.GetAsync(closeUrl, ct);

        _logger.LogInformation("[{Controller}] Шлагбаум закрыт (реле #{RelayId})", Name, relayId);
    }

    public async Task<bool> HealthCheckAsync(CancellationToken ct = default)
    {
        try
        {
            var response = await _http.GetAsync("/", ct);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[{Controller}] HealthCheck не пройден", Name);
            return false;
        }
    }

    public void Dispose() => _http.Dispose();
}
