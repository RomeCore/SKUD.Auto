using SKUD.Auto.Data.Models;

namespace SKUD.Auto.Services
{
    public interface IAccessRuleService
    {
        Task<List<AccessRule>> GetAllAsync();
        Task<AccessRule?> GetByIdAsync(int id);
        Task<List<AccessRule>> GetByVehicleAsync(int vehicleId);
        Task<List<AccessRule>> GetByCheckpointAsync(int checkpointId);
        Task<AccessRule> CreateAsync(AccessRule rule);
        Task<AccessRule> UpdateAsync(AccessRule rule);
        Task DeleteAsync(int id);
        Task<bool> CheckAccessAsync(int vehicleId, int checkpointId);
        Task<AccessRule?> GetByVehicleAndCheckpointAsync(int vehicleId, int checkpointId);
    }
}