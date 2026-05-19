using SKUD.Auto.Data.Models;

namespace SKUD.Auto.Services
{
    public interface IVehicleService
    {
        Task<List<Vehicle>> GetAllAsync();
        Task<Vehicle?> GetByIdAsync(int id);
        Task<List<Vehicle>> GetByOwnerAsync(int ownerId);
        Task<Vehicle> CreateAsync(Vehicle vehicle);
        Task<Vehicle> UpdateAsync(Vehicle vehicle);
        Task DeleteAsync(int id);
        Task<List<Vehicle>> SearchAsync(string query);
        Task<Vehicle?> GetByLicensePlateAsync(string licensePlate);
    }
}