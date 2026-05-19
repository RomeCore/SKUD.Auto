using SKUD.Auto.Data.Models;

namespace SKUD.Auto.Services
{
    public interface ICheckpointService
    {
        Task<List<Checkpoint>> GetAllAsync();
        Task<Checkpoint?> GetByIdAsync(int id);
        Task<Checkpoint> CreateAsync(Checkpoint checkpoint);
        Task<Checkpoint> UpdateAsync(Checkpoint checkpoint);
        Task DeleteAsync(int id);
        Task<List<Checkpoint>> GetActiveAsync();
    }
}