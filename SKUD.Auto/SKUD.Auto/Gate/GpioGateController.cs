using System.Device.Gpio;
using Microsoft.Extensions.Logging;

namespace SKUD.Auto.Gate;

/// <summary>
/// Управление шлагбаумом через GPIO-пины одноплатного компьютера (Raspberry Pi, Orange Pi и др.).
/// Использует библиотеку System.Device.Gpio.
/// </summary>
public class GpioGateController : IGateController, IDisposable
{
    private readonly GateControllerConfig _config;
    private readonly ILogger<GpioGateController> _logger;
    private GpioController? _gpio;
    private readonly int _pin;
    private readonly PinValue _openValue;
    private readonly PinValue _closeValue;
    private readonly object _lock = new();

    public string Name { get; }

    public GpioGateController(
        string name,
        GateControllerConfig config,
        ILogger<GpioGateController> logger)
    {
        Name = name;
        _config = config;
        _logger = logger;
        _pin = config.GpioPin;

        // Определяем уровень сигнала для открытия/закрытия
        _openValue = string.Equals(config.GpioOpenValue, "Low", StringComparison.OrdinalIgnoreCase)
            ? PinValue.Low
            : PinValue.High;

        _closeValue = _openValue == PinValue.High ? PinValue.Low : PinValue.High;

        _logger.LogInformation(
            "[{Controller}] GPIO-контроллер создан: пин #{Pin}, " +
            "открытие = {OpenValue}, закрытие = {CloseValue}, схема = {Scheme}",
            Name, _pin, _openValue, _closeValue, config.PinNumberingScheme);
    }

    /// <summary>
    /// Инициализация GPIO-контроллера (открытие пина).
    /// </summary>
    private GpioController GetOrInitController()
    {
        if (_gpio is not null)
            return _gpio;

        lock (_lock)
        {
            if (_gpio is not null)
                return _gpio;

            var numberingScheme = string.Equals(
                _config.PinNumberingScheme, "Logical",
                StringComparison.OrdinalIgnoreCase)
                ? PinNumberingScheme.Logical
                : PinNumberingScheme.Board;

            _gpio = new GpioController(numberingScheme);
            _gpio.OpenPin(_pin, PinMode.Output, PinValue.Low);

            _logger.LogInformation(
                "[{Controller}] GPIO-пин #{Pin} открыт (схема: {Scheme})",
                Name, _pin, numberingScheme);

            return _gpio;
        }
    }

    /// <summary>
    /// Открыть шлагбаум — подать импульс на GPIO-пин.
    /// </summary>
    public async Task OpenGateAsync(int relayId, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "[{Controller}] Открытие шлагбаума: пин #{Pin} -> {Value} (импульс {Pulse} мс)",
            Name, _pin, _openValue, _config.PulseDurationMs);

        try
        {
            var gpio = GetOrInitController();

            // Включаем реле (подаём сигнал)
            gpio.Write(_pin, _openValue);

            // Ждём длительность импульса
            await Task.Delay(_config.PulseDurationMs, ct);

            // Выключаем реле (возвращаем в исходное состояние)
            gpio.Write(_pin, _closeValue);

            _logger.LogInformation(
                "[{Controller}] Шлагбаум открыт (пин #{Pin})", Name, _pin);
        }
        catch (OperationCanceledException)
        {
            // При отмене тоже выключаем пин
            try { GetOrInitController().Write(_pin, _closeValue); }
            catch { /* игнорируем */ }

            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "[{Controller}] Ошибка открытия шлагбаума (пин #{Pin})",
                Name, _pin);
            throw;
        }
    }

    /// <summary>
    /// Закрыть шлагбаум — просто установить пин в неактивное состояние.
    /// </summary>
    public Task CloseGateAsync(int relayId, CancellationToken ct = default)
    {
        _logger.LogInformation(
            "[{Controller}] Закрытие шлагбаума: пин #{Pin} -> {Value}",
            Name, _pin, _closeValue);

        try
        {
            var gpio = GetOrInitController();
            gpio.Write(_pin, _closeValue);

            _logger.LogInformation(
                "[{Controller}] Шлагбаум закрыт (пин #{Pin})", Name, _pin);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "[{Controller}] Ошибка закрытия шлагбаума (пин #{Pin})",
                Name, _pin);
            throw;
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Проверка доступности GPIO-контроллера и состояния пина.
    /// </summary>
    public Task<bool> HealthCheckAsync(CancellationToken ct = default)
    {
        try
        {
            var gpio = GetOrInitController();
            var mode = gpio.GetPinMode(_pin);

            var isOpen = gpio.IsPinOpen(_pin) && mode == PinMode.Output;

            _logger.LogDebug(
                "[{Controller}] HealthCheck: пин #{Pin} открыт = {IsOpen}, режим = {Mode}",
                Name, _pin, isOpen, mode);

            return Task.FromResult(isOpen);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "[{Controller}] HealthCheck не пройден (пин #{Pin})",
                Name, _pin);
            return Task.FromResult(false);
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_gpio is not null)
            {
                try
                {
                    _gpio.Write(_pin, _closeValue);
                    _gpio.ClosePin(_pin);
                    _gpio.Dispose();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "[{Controller}] Ошибка при освобождении GPIO-пина #{Pin}",
                        Name, _pin);
                }

                _gpio = null;
                _logger.LogInformation(
                    "[{Controller}] GPIO-ресурсы освобождены", Name);
            }
        }
    }
}
