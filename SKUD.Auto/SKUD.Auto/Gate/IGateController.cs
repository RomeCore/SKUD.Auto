namespace SKUD.Auto.Gate;

/// <summary>
/// Интерфейс контроллера шлагбаума/ворота.
/// Каждый экземпляр привязан к конкретному физическому устройству (реле, COM-порт и т.д.).
/// </summary>
public interface IGateController
{
    /// <summary>
    /// Уникальное имя контроллера в конфигурации.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Открыть шлагбаум (подать импульс на реле).
    /// </summary>
    /// <param name="relayId">Номер канала реле (если многоканальное реле, иначе 0 или 1).</param>
    Task OpenGateAsync(int relayId, CancellationToken ct = default);

    /// <summary>
    /// Принудительно закрыть шлагбаум.
    /// </summary>
    Task CloseGateAsync(int relayId, CancellationToken ct = default);

    /// <summary>
    /// Проверить доступность контроллера.
    /// </summary>
    Task<bool> HealthCheckAsync(CancellationToken ct = default);
}
