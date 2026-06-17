using Microsoft.EntityFrameworkCore;
using SKUD.Auto.Data;
using SKUD.Auto.Data.Models;

namespace SKUD.Auto.Services
{
    public class CheckpointService : ICheckpointService
    {
        private readonly ApplicationDbContext _context;

        public CheckpointService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<Checkpoint>> GetAllAsync()
        {
            return await _context.Checkpoints
                .Include(c => c.Cameras)
                .OrderBy(c => c.Name)
                .ToListAsync();
        }

        public async Task<Checkpoint?> GetByIdAsync(int id)
        {
            return await _context.Checkpoints
                .Include(c => c.Cameras)
                .Include(c => c.AccessRules)
                .FirstOrDefaultAsync(c => c.Id == id);
        }

        public async Task<Checkpoint> CreateAsync(Checkpoint checkpoint)
        {
            _context.Checkpoints.Add(checkpoint);
            await _context.SaveChangesAsync();
            return checkpoint;
        }

        public async Task<Checkpoint> UpdateAsync(Checkpoint checkpoint)
        {
            var existingCheckpoint = await _context.Checkpoints.FindAsync(checkpoint.Id);
            if (existingCheckpoint == null)
                throw new ArgumentException($"Checkpoint with ID {checkpoint.Id} not found");

            existingCheckpoint.Name = checkpoint.Name;
            existingCheckpoint.Description = checkpoint.Description;
            existingCheckpoint.IsActive = checkpoint.IsActive;
            existingCheckpoint.Location = checkpoint.Location;
            existingCheckpoint.ControllerName = checkpoint.ControllerName;
            existingCheckpoint.RelayId = checkpoint.RelayId;
            existingCheckpoint.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            return existingCheckpoint;
        }

        public async Task DeleteAsync(int id)
        {
            var checkpoint = await _context.Checkpoints.FindAsync(id);
            if (checkpoint != null)
            {
                _context.Checkpoints.Remove(checkpoint);
                await _context.SaveChangesAsync();
            }
        }

        public async Task<List<Checkpoint>> GetActiveAsync()
        {
            return await _context.Checkpoints
                .Where(c => c.IsActive)
                .Include(c => c.Cameras.Where(cam => cam.Status == CameraStatus.Active))
                .OrderBy(c => c.Name)
                .ToListAsync();
        }
    }
}