using SKUD.Auto.Data.Models;

namespace SKUD.Auto.Services
{
    public interface IJournalService
    {
        Task<List<JournalEntry>> GetAllAsync();
        Task<JournalEntry?> GetByIdAsync(int id);
        Task<JournalEntry> CreateAsync(JournalEntry entry);
        Task<List<JournalEntry>> SearchAsync(
            string? licensePlate,
            int? checkpointId,
            int? cameraId,
            DateTime? fromDate,
            DateTime? toDate,
            AccessDecision? decision);
        Task<List<JournalEntry>> GetRecentAsync(int count = 50);
    }
}