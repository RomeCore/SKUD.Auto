using Microsoft.EntityFrameworkCore;
using SKUD.Auto.Data;
using SKUD.Auto.Data.Models;

namespace SKUD.Auto.Services
{
    public class AccessRuleService : IAccessRuleService
    {
        private readonly ApplicationDbContext _context;

        public AccessRuleService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<AccessRule>> GetAllAsync()
        {
            return await _context.AccessRules
                .Include(r => r.Vehicle)
                .Include(r => r.Checkpoint)
                .OrderBy(r => r.Vehicle.LicensePlate)
                .ThenBy(r => r.Checkpoint.Name)
                .ToListAsync();
        }

        public async Task<AccessRule?> GetByIdAsync(int id)
        {
            return await _context.AccessRules
                .Include(r => r.Vehicle)
                .Include(r => r.Checkpoint)
                .FirstOrDefaultAsync(r => r.Id == id);
        }

        public async Task<List<AccessRule>> GetByVehicleAsync(int vehicleId)
        {
            return await _context.AccessRules
                .Where(r => r.VehicleId == vehicleId)
                .Include(r => r.Checkpoint)
                .OrderBy(r => r.Checkpoint.Name)
                .ToListAsync();
        }

        public async Task<List<AccessRule>> GetByCheckpointAsync(int checkpointId)
        {
            return await _context.AccessRules
                .Where(r => r.CheckpointId == checkpointId)
                .Include(r => r.Vehicle)
                .OrderBy(r => r.Vehicle.LicensePlate)
                .ToListAsync();
        }

        public async Task<AccessRule> CreateAsync(AccessRule rule)
        {
            _context.AccessRules.Add(rule);
            await _context.SaveChangesAsync();
            return rule;
        }

        public async Task<AccessRule> UpdateAsync(AccessRule rule)
        {
            var existingRule = await _context.AccessRules.FindAsync(rule.Id);
            if (existingRule == null)
                throw new ArgumentException($"Access rule with ID {rule.Id} not found");

            existingRule.VehicleId = rule.VehicleId;
            existingRule.CheckpointId = rule.CheckpointId;
            existingRule.AccessType = rule.AccessType;
            existingRule.ValidFrom = rule.ValidFrom;
            existingRule.ValidTo = rule.ValidTo;
            existingRule.IsActive = rule.IsActive;
            existingRule.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            return existingRule;
        }

        public async Task DeleteAsync(int id)
        {
            var rule = await _context.AccessRules.FindAsync(id);
            if (rule != null)
            {
                _context.AccessRules.Remove(rule);
                await _context.SaveChangesAsync();
            }
        }

        public async Task<bool> CheckAccessAsync(int vehicleId, int checkpointId)
        {
            var rule = await GetByVehicleAndCheckpointAsync(vehicleId, checkpointId);
            if (rule == null)
                return false;

            return rule.IsValidAt(DateTime.UtcNow);
        }

        public async Task<AccessRule?> GetByVehicleAndCheckpointAsync(int vehicleId, int checkpointId)
        {
            return await _context.AccessRules
                .FirstOrDefaultAsync(r => 
                    r.VehicleId == vehicleId && 
                    r.CheckpointId == checkpointId);
        }
    }
}