using Microsoft.EntityFrameworkCore;
using SKUD.Auto.Data;
using SKUD.Auto.Data.Models;
using SKUD.Auto.Services.Detection;

namespace SKUD.Auto.Services
{
    public class CameraService : ICameraService
    {
        private readonly ApplicationDbContext _context;
        private readonly CameraStreamBackgroundService _streamService;

        public CameraService(ApplicationDbContext context, CameraStreamBackgroundService streamService)
        {
            _context = context;
            _streamService = streamService;
        }

        public async Task<List<Camera>> GetAllAsync()
        {
            return await _context.Cameras
                .Include(c => c.Checkpoint)
                .OrderBy(c => c.Name)
                .ToListAsync();
        }

        public async Task<Camera?> GetByIdAsync(int id)
        {
            return await _context.Cameras
                .Include(c => c.Checkpoint)
                .FirstOrDefaultAsync(c => c.Id == id);
        }

        public async Task<List<Camera>> GetByCheckpointAsync(int checkpointId)
        {
            return await _context.Cameras
                .Where(c => c.CheckpointId == checkpointId)
                .Include(c => c.Checkpoint)
                .OrderBy(c => c.Name)
                .ToListAsync();
        }

        public async Task<Camera> CreateAsync(Camera camera)
        {
            _context.Cameras.Add(camera);
            await _context.SaveChangesAsync();
            _streamService.TriggerRefresh();
            return camera;
        }

        public async Task<Camera> UpdateAsync(Camera camera)
        {
            var existingCamera = await _context.Cameras.FindAsync(camera.Id);
            if (existingCamera == null)
                throw new ArgumentException($"Camera with ID {camera.Id} not found");

            existingCamera.Name = camera.Name;
            existingCamera.StreamUrl = camera.StreamUrl;
            existingCamera.Status = camera.Status;
            existingCamera.CheckpointId = camera.CheckpointId;
            existingCamera.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            _streamService.TriggerRefresh();
            return existingCamera;
        }

        public async Task DeleteAsync(int id)
        {
            var camera = await _context.Cameras.FindAsync(id);
            if (camera != null)
            {
                _context.Cameras.Remove(camera);
                await _context.SaveChangesAsync();
                _streamService.TriggerRefresh();
            }
        }

        public async Task UpdateStatusAsync(int cameraId, CameraStatus status)
        {
            var camera = await _context.Cameras.FindAsync(cameraId);
            if (camera == null)
                throw new ArgumentException($"Camera with ID {cameraId} not found");

            camera.Status = status;
            camera.LastActiveTime = status == CameraStatus.Active ? DateTime.UtcNow : null;
            camera.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            _streamService.TriggerRefresh();
        }
    }
}
