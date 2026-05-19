using Microsoft.EntityFrameworkCore;
using SKUD.Auto.Data;
using SKUD.Auto.Data.Models;

namespace SKUD.Auto.Services
{
    public class VehicleService : IVehicleService
    {
        private readonly ApplicationDbContext _context;

        public VehicleService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<Vehicle>> GetAllAsync()
        {
            return await _context.Vehicles
                .Include(v => v.Owner)
                .OrderBy(v => v.LicensePlate)
                .ToListAsync();
        }

        public async Task<Vehicle?> GetByIdAsync(int id)
        {
            return await _context.Vehicles
                .Include(v => v.Owner)
                .Include(v => v.AccessRules)
                .FirstOrDefaultAsync(v => v.Id == id);
        }

        public async Task<List<Vehicle>> GetByOwnerAsync(int ownerId)
        {
            return await _context.Vehicles
                .Where(v => v.OwnerId == ownerId)
                .Include(v => v.Owner)
                .OrderBy(v => v.LicensePlate)
                .ToListAsync();
        }

        public async Task<Vehicle> CreateAsync(Vehicle vehicle)
        {
            _context.Vehicles.Add(vehicle);
            await _context.SaveChangesAsync();
            return vehicle;
        }

        public async Task<Vehicle> UpdateAsync(Vehicle vehicle)
        {
            var existingVehicle = await _context.Vehicles.FindAsync(vehicle.Id);
            if (existingVehicle == null)
                throw new ArgumentException($"Vehicle with ID {vehicle.Id} not found");

            existingVehicle.LicensePlate = vehicle.LicensePlate;
            existingVehicle.Brand = vehicle.Brand;
            existingVehicle.Model = vehicle.Model;
            existingVehicle.Color = vehicle.Color;
            existingVehicle.Year = vehicle.Year;
            existingVehicle.OwnerId = vehicle.OwnerId;
            existingVehicle.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            return existingVehicle;
        }

        public async Task DeleteAsync(int id)
        {
            var vehicle = await _context.Vehicles.FindAsync(id);
            if (vehicle != null)
            {
                _context.Vehicles.Remove(vehicle);
                await _context.SaveChangesAsync();
            }
        }

        public async Task<Vehicle?> GetByLicensePlateAsync(string licensePlate)
        {
            return await _context.Vehicles
                .Include(v => v.Owner)
                .Include(v => v.AccessRules)
                .FirstOrDefaultAsync(v => v.LicensePlate == licensePlate);
        }

        public async Task<List<Vehicle>> SearchAsync(string query)
        {
            return await _context.Vehicles
                .Include(v => v.Owner)
                .Where(v => v.LicensePlate.Contains(query) || 
                           v.Brand.Contains(query) || 
                           v.Model.Contains(query) ||
                           v.Owner.LastName.Contains(query) ||
                           v.Owner.FirstName.Contains(query))
                .OrderBy(v => v.LicensePlate)
                .ToListAsync();
        }
    }
}