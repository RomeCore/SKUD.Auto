using SKUD.Auto.Data.Models;

namespace SKUD.Auto.Services
{
    public interface ICameraService
    {
        Task<List<Camera>> GetAllAsync();
        Task<Camera?> GetByIdAsync(int id);
        Task<List<Camera>> GetByCheckpointAsync(int checkpointId);
        Task<Camera> CreateAsync(Camera camera);
        Task<Camera> UpdateAsync(Camera camera);
        Task DeleteAsync(int id);
        Task UpdateStatusAsync(int cameraId, CameraStatus status);
    }
}