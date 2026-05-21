using System.IO.Ports;
using Microsoft.Extensions.Logging;

namespace SKUD.Auto.Gate;

/// <summary>
/// Управление шлагбаумом через COM-порт (Arduino, USB-Relay и т.п.).
/// </summary>
public class SerialGateController : IGateController, IDisposable
{
    private readonly GateControllerConfig _config;
    private readonly ILogger<SerialGateController> _logger;
    private SerialPort? _serialPort;

    public string Name { get; }

    public SerialGateController(
        string name,
        GateControllerConfig config,
        ILogger<SerialGateController> logger)
    {
        Name = name;
        _config = config;
        _logger = logger;
    }

    private SerialPort GetOrOpenPort()
    {
        if (_serialPort is { IsOpen: true })
            return _serialPort;

        _serialPort?.Dispose();
        _serialPort = new SerialPort(_config.PortName, _config.BaudRate)
        {
            ReadTimeout = 1000,
            WriteTimeout = 1000
        };

        try
        {
            _serialPort.Open();
            _logger.LogInformation("[{Controller}] COM-порт {Port} открыт", Name, _config.PortName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[{Controller}] Не удалось открыть COM-порт {Port}", Name, _config.PortName);
            throw;
        }

        return _serialPort;
    }

    public async Task OpenGateAsync(int relayId, CancellationToken ct = default)
    {
        var command = _config.OpenCommand.Replace("{id}", relayId.ToString());
        _logger.LogInformation("[{Controller}] Отправка команды открытия: {Cmd}", Name, command);

        await SendCommandAsync(command, ct);

        // Импульс
        await Task.Delay(_config.PulseDurationMs, ct);

        var closeCommand = _config.CloseCommand.Replace("{id}", relayId.ToString());
        await SendCommandAsync(closeCommand, ct);

        _logger.LogInformation("[{Controller}] Шлагбаум открыт (реле #{RelayId})", Name, relayId);
    }

    public async Task CloseGateAsync(int relayId, CancellationToken ct = default)
    {
        var command = _config.CloseCommand.Replace("{id}", relayId.ToString());
        _logger.LogInformation("[{Controller}] Отправка команды закрытия: {Cmd}", Name, command);

        await SendCommandAsync(command, ct);

        _logger.LogInformation("[{Controller}] Шлагбаум закрыт (реле #{RelayId})", Name, relayId);
    }

    private Task SendCommandAsync(string command, CancellationToken ct)
    {
        return Task.Run(() =>
        {
            try
            {
                var port = GetOrOpenPort();
                port.WriteLine(command);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[{Controller}] Ошибка отправки команды {Cmd}", Name, command);
                throw;
            }
        }, ct);
    }

    public Task<bool> HealthCheckAsync(CancellationToken ct = default)
    {
        try
        {
            var port = GetOrOpenPort();
            return Task.FromResult(port.IsOpen);
        }
        catch
        {
            return Task.FromResult(false);
        }
    }

    public void Dispose()
    {
        _serialPort?.Close();
        _serialPort?.Dispose();
    }
}
