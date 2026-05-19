using Microsoft.EntityFrameworkCore;
using SKUD.Auto.Data;
using SKUD.Auto.Data.Models;

namespace SKUD.Auto.Services
{
    public class OwnerService : IOwnerService
    {
        private readonly ApplicationDbContext _context;

        public OwnerService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<Owner>> GetAllAsync()
        {
            return await _context.Owners
                .Include(o => o.Vehicles)
                .OrderBy(o => o.LastName)
                .ThenBy(o => o.FirstName)
                .ToListAsync();
        }

        public async Task<Owner?> GetByIdAsync(int id)
        {
            return await _context.Owners
                .Include(o => o.Vehicles)
                .FirstOrDefaultAsync(o => o.Id == id);
        }

        public async Task<Owner> CreateAsync(Owner owner)
        {
            _context.Owners.Add(owner);
            await _context.SaveChangesAsync();
            return owner;
        }

        public async Task<Owner> UpdateAsync(Owner owner)
        {
            var existingOwner = await _context.Owners.FindAsync(owner.Id);
            if (existingOwner == null)
                throw new ArgumentException($"Owner with ID {owner.Id} not found");

            existingOwner.FirstName = owner.FirstName;
            existingOwner.LastName = owner.LastName;
            existingOwner.MiddleName = owner.MiddleName;
            existingOwner.PhoneNumber = owner.PhoneNumber;
            existingOwner.Email = owner.Email;
            existingOwner.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            return existingOwner;
        }

        public async Task DeleteAsync(int id)
        {
            var owner = await _context.Owners.FindAsync(id);
            if (owner != null)
            {
                _context.Owners.Remove(owner);
                await _context.SaveChangesAsync();
            }
        }

        public async Task<List<Owner>> SearchAsync(string? query)
        {
            if (string.IsNullOrWhiteSpace(query))
                return await GetAllAsync();

            query = query.ToLower();
            return await _context.Owners
                .Where(o => 
                    o.FirstName.ToLower().Contains(query) ||
                    o.LastName.ToLower().Contains(query) ||
                    o.PhoneNumber.Contains(query) ||
                    o.Email.ToLower().Contains(query))
                .Include(o => o.Vehicles)
                .OrderBy(o => o.LastName)
                .ThenBy(o => o.FirstName)
                .ToListAsync();
        }
    }
}