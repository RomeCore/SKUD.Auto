using SKUD.Auto.Data.Models;

namespace SKUD.Auto.Services
{
    public interface IOwnerService
    {
        Task<List<Owner>> GetAllAsync();
        Task<Owner?> GetByIdAsync(int id);
        Task<Owner> CreateAsync(Owner owner);
        Task<Owner> UpdateAsync(Owner owner);
        Task DeleteAsync(int id);
        Task<List<Owner>> SearchAsync(string? query);
    }
}