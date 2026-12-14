using FixFlow.Application.Interfaces;
using FixFlow.Domain.Entities;
using FixFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FixFlow.Infrastructure.Persistence;

public static class DbInitializer
{
    public static async Task InitializeAsync(
        FixFlowDbContext db,
        IPasswordHasher passwordHasher,
        IRagAiService ragAiService,
        bool useMigrations = false,
        CancellationToken ct = default)
    {
        if (useMigrations && db.Database.IsNpgsql())
        {
            await db.Database.MigrateAsync(ct);
        }
        else
        {
            await db.Database.EnsureCreatedAsync(ct);
        }

        if (!await db.Categories.AnyAsync(ct))
        {
            var categories = new List<Category>
            {
                new() { Name = "IT Support", Description = "Computers, projectors, lab workstations, software, and campus IT issues." },
                new() { Name = "Electrical", Description = "Lighting, power outlets, circuit breakers, UPS, and wiring faults." },
                new() { Name = "Internet", Description = "Wi-Fi connectivity, Ethernet ports, switches, and network drops." },
                new() { Name = "Maintenance", Description = "Doors, locks, plumbing, HVAC, air conditioning, and general building repairs." },
                new() { Name = "Cleaning", Description = "Janitorial requests, spills, sanitization, and waste disposal." },
                new() { Name = "Furniture", Description = "Desks, chairs, whiteboards, cabinets, and lecture hall seating." }
            };
            db.Categories.AddRange(categories);
            await db.SaveChangesAsync(ct);
        }

        if (!await db.Users.AnyAsync(ct))
        {
            var admin = new User
            {
                Name = "Ali Hamza (Admin)",
                Email = "admin@fixflow.edu.pk",
                PasswordHash = passwordHasher.Hash("Admin@123"),
                Role = UserRole.Administrator,
                IsActive = true
            };
            var tech1 = new User
            {
                Name = "Ammar Ishfaq (IT Tech)",
                Email = "tech.it@fixflow.edu.pk",
                PasswordHash = passwordHasher.Hash("Tech@123"),
                Role = UserRole.Technician,
                IsActive = true
            };
            var tech2 = new User
            {
                Name = "Abu Hurairah (Facilities Tech)",
                Email = "tech.maint@fixflow.edu.pk",
                PasswordHash = passwordHasher.Hash("Tech@123"),
                Role = UserRole.Technician,
                IsActive = true
            };
            var requester = new User
            {
                Name = "Ayesha Khan (Student)",
                Email = "requester@fixflow.edu.pk",
                PasswordHash = passwordHasher.Hash("User@123"),
                Role = UserRole.Requester,
                IsActive = true
            };

            db.Users.AddRange(admin, tech1, tech2, requester);
            await db.SaveChangesAsync(ct);

            var itCat = await db.Categories.FirstAsync(c => c.Name == "IT Support", ct);
            var netCat = await db.Categories.FirstAsync(c => c.Name == "Internet", ct);
            var elecCat = await db.Categories.FirstAsync(c => c.Name == "Electrical", ct);

            var req1 = new ServiceRequest
            {
                UserId = requester.Id,
                CategoryId = itCat.Id,
                AssignedTechnicianId = tech1.Id,
                Title = "Lab C-204 Projector HDMI Port Loose",
                Description = "Projector in Computer Lab C-204 flickers whenever the podium HDMI cable is touched.",
                Priority = RequestPriority.High,
                Status = RequestStatus.InProgress,
                CreatedAt = DateTime.UtcNow.AddHours(-10),
                UpdatedAt = DateTime.UtcNow.AddHours(-2)
            };

            var req2 = new ServiceRequest
            {
                UserId = requester.Id,
                CategoryId = netCat.Id,
                Title = "Library 2nd Floor Wi-Fi Packet Loss",
                Description = "Students on the east wing cannot connect to campus eduroam SSID consistently.",
                Priority = RequestPriority.Critical,
                Status = RequestStatus.Pending,
                CreatedAt = DateTime.UtcNow.AddHours(-4),
                UpdatedAt = DateTime.UtcNow.AddHours(-4)
            };

            var req3 = new ServiceRequest
            {
                UserId = requester.Id,
                CategoryId = elecCat.Id,
                AssignedTechnicianId = tech2.Id,
                Title = "Faculty Lounge AC Breaker Tripping",
                Description = "Main AC breaker trips 5 minutes after startup in Room B-110.",
                Priority = RequestPriority.Medium,
                Status = RequestStatus.Resolved,
                ResolutionDetails = "Replaced faulty 32A circuit breaker and tested under load for 30 minutes.",
                CreatedAt = DateTime.UtcNow.AddDays(-2),
                UpdatedAt = DateTime.UtcNow.AddHours(-6)
            };

            db.Requests.AddRange(req1, req2, req3);
            await db.SaveChangesAsync(ct);

            db.StaffAssignments.AddRange(
                new StaffAssignment { RequestId = req1.Id, StaffId = tech1.Id, AssignedById = admin.Id, Notes = "Inspect podium cabling before 3 PM lab." },
                new StaffAssignment { RequestId = req3.Id, StaffId = tech2.Id, AssignedById = admin.Id, Notes = "Electrical inspection needed." }
            );

            db.RequestUpdates.AddRange(
                new RequestUpdate { RequestId = req1.Id, StaffId = requester.Id, Status = RequestStatus.Pending, Remarks = "Service request submitted." },
                new RequestUpdate { RequestId = req1.Id, StaffId = admin.Id, Status = RequestStatus.Assigned, Remarks = "Assigned to Ammar Ishfaq (IT Tech)." },
                new RequestUpdate { RequestId = req1.Id, StaffId = tech1.Id, Status = RequestStatus.InProgress, Remarks = "Ordered replacement HDMI wall plate; temporary cable installed." },
                new RequestUpdate { RequestId = req2.Id, StaffId = requester.Id, Status = RequestStatus.Pending, Remarks = "Service request submitted." },
                new RequestUpdate { RequestId = req3.Id, StaffId = tech2.Id, Status = RequestStatus.Resolved, Remarks = "Replaced faulty 32A circuit breaker and verified voltage stability." }
            );

            await db.SaveChangesAsync(ct);
        }

        await ragAiService.EnsureSeedDocumentsIndexedAsync(ct);
    }
}
