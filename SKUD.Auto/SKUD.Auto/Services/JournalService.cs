using Microsoft.EntityFrameworkCore;
using SKUD.Auto.Data;
using SKUD.Auto.Data.Models;

namespace SKUD.Auto.Services
{
    public class JournalService : IJournalService
    {
        private readonly ApplicationDbContext _context;

        public JournalService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<JournalEntry>> GetAllAsync()
        {
            return await _context.JournalEntries
                .Include(j => j.Checkpoint)
                .Include(j => j.Camera)
                .Include(j => j.Vehicle)
                .OrderByDescending(j => j.Timestamp)
                .ToListAsync();
        }

        public async Task<JournalEntry?> GetByIdAsync(int id)
        {
            return await _context.JournalEntries
                .Include(j => j.Checkpoint)
                .Include(j => j.Camera)
                .Include(j => j.Vehicle)
                .FirstOrDefaultAsync(j => j.Id == id);
        }

        public async Task<JournalEntry> CreateAsync(JournalEntry entry)
        {
            _context.JournalEntries.Add(entry);
            await _context.SaveChangesAsync();
            return entry;
        }

        public async Task<List<JournalEntry>> SearchAsync(
            string? licensePlate,
            int? checkpointId,
            int? cameraId,
            DateTime? fromDate,
            DateTime? toDate,
            AccessDecision? decision)
        {
            var query = _context.JournalEntries
                .Include(j => j.Checkpoint)
                .Include(j => j.Camera)
                .Include(j => j.Vehicle)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(licensePlate))
            {
                query = query.Where(j => 
                    j.LicensePlate.Contains(licensePlate) ||
                    (j.RecognizedPlate != null && j.RecognizedPlate.Contains(licensePlate)));
            }

            if (checkpointId.HasValue)
            {
                query = query.Where(j => j.CheckpointId == checkpointId.Value);
            }

            if (cameraId.HasValue)
            {
                query = query.Where(j => j.CameraId == cameraId.Value);
            }

            if (fromDate.HasValue)
            {
                query = query.Where(j => j.Timestamp >= fromDate.Value);
            }

            if (toDate.HasValue)
            {
                query = query.Where(j => j.Timestamp <= toDate.Value);
            }

            if (decision.HasValue)
            {
                query = query.Where(j => j.Decision == decision.Value);
            }

            return await query
                .OrderByDescending(j => j.Timestamp)
                .ToListAsync();
        }

        public async Task<List<JournalEntry>> GetRecentAsync(int count = 50)
        {
            return await _context.JournalEntries
                .Include(j => j.Checkpoint)
                .Include(j => j.Camera)
                .Include(j => j.Vehicle)
                .OrderByDescending(j => j.Timestamp)
                .Take(count)
                .ToListAsync();
        }
    }
}