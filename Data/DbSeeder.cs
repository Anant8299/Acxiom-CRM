using AcxiomCRM.Common;
using AcxiomCRM.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AcxiomCRM.Data;

/// <summary>Idempotent demo seed. Inserts directly through the DbContext (no services, no audit rows).</summary>
public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider sp, IConfiguration config, ILogger logger)
    {
        var db = sp.GetRequiredService<ApplicationDbContext>();
        var roles = sp.GetRequiredService<RoleManager<IdentityRole>>();
        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();

        foreach (var r in Roles.AllRoles)
            if (!await roles.RoleExistsAsync(r))
                await roles.CreateAsync(new IdentityRole(r));

        var password = config["Seed:DefaultPassword"];
        if (string.IsNullOrWhiteSpace(password))
        {
            password = "Acxiom@123";
            logger.LogWarning("Seed:DefaultPassword is not set; using the development default.");
        }

        var admin = await EnsureUser(users, "admin@acxiomcrm.local", "System Admin", Roles.Admin, null, password);
        var manager = await EnsureUser(users, "manager@acxiomcrm.local", "Meera Manager", Roles.Manager, null, password);
        var s1 = await EnsureUser(users, "sales1@acxiomcrm.local", "Sahil Sales", Roles.SalesExecutive, manager.Id, password);
        var s2 = await EnsureUser(users, "sales2@acxiomcrm.local", "Sneha Sales", Roles.SalesExecutive, manager.Id, password);
        var s3 = await EnsureUser(users, "sales3@acxiomcrm.local", "Sameer Sales", Roles.SalesExecutive, null, password);

        if (await db.Customers.IgnoreQueryFilters().AnyAsync()) return;

        var today = DateHelper.Today;
        var now = DateTime.Now;

        Customer C(int n, string name, string email, string phone, string company, string city, string state, string owner) => new()
        {
            CustomerCode = $"CUS-{n:0000}", CustomerName = name, Email = email, Phone = phone, CompanyName = company,
            City = city, State = state, Status = CustomerStatus.Active, AssignedTo = owner, CreatedBy = admin.Id,
            CreatedDate = now.AddDays(-60 + n * 5)
        };

        var customers = new List<Customer>
        {
            C(1, "Ravi Traders", "ravi@traders.in", "9876543210", "Ravi Traders Pvt Ltd", "Patna", "Bihar", s1.Id),
            C(2, "Kiran Textiles", "kiran@textiles.in", "9876543211", "Kiran Textiles", "Surat", "Gujarat", s1.Id),
            C(3, "Mehta Foods", "contact@mehtafoods.in", "9876543212", "Mehta Foods LLP", "Pune", "Maharashtra", s2.Id),
            C(4, "Nair Logistics", "ops@nairlogistics.in", "9876543213", "Nair Logistics", "Kochi", "Kerala", s2.Id),
            C(5, "Singh Motors", "sales@singhmotors.in", "9876543214", "Singh Motors", "Ludhiana", "Punjab", s3.Id),
        };
        customers[3].Status = CustomerStatus.Inactive;
        db.Customers.AddRange(customers);
        await db.SaveChangesAsync();

        Lead L(int n, string name, string company, LeadSource src, LeadStatus st, LeadPriority pr, decimal value, string owner) => new()
        {
            LeadCode = $"LED-{n:0000}", LeadName = name, CompanyName = company, Email = $"lead{n}@example.com",
            Phone = $"91234567{n:00}", Source = src, Status = st, Priority = pr, ExpectedValue = value,
            AssignedTo = owner, CreatedBy = admin.Id, CreatedDate = now.AddDays(-40 + n * 3)
        };

        var leads = new List<Lead>
        {
            L(1, "Anita Sharma", "Sharma Exports", LeadSource.Website, LeadStatus.New, LeadPriority.High, 150000, s1.Id),
            L(2, "Vikram Rao", "Rao Electricals", LeadSource.Referral, LeadStatus.Contacted, LeadPriority.Medium, 80000, s1.Id),
            L(3, "Pooja Iyer", "Iyer Pharma", LeadSource.Event, LeadStatus.Qualified, LeadPriority.High, 300000, s2.Id),
            L(4, "Arjun Das", "Das Builders", LeadSource.ColdCall, LeadStatus.Unqualified, LeadPriority.Low, 20000, s2.Id),
            L(5, "Kavya Menon", "Menon Retail", LeadSource.SocialMedia, LeadStatus.Converted, LeadPriority.Medium, 120000, s1.Id),
            L(6, "Rohit Gupta", "Gupta Steels", LeadSource.EmailCampaign, LeadStatus.Lost, LeadPriority.Low, 50000, s3.Id),
        };
        leads[4].ConvertedCustomerId = customers[1].CustomerId;
        leads[4].ConvertedDate = now.AddDays(-10);
        db.Leads.AddRange(leads);
        await db.SaveChangesAsync();

        Opportunity O(string name, Customer c, decimal amount, OpportunityStage stage, int prob, DateTime close, DateTime? closed) => new()
        {
            OpportunityName = name, CustomerId = c.CustomerId, Amount = amount, Stage = stage,
            Probability = stage == OpportunityStage.Won ? 100 : stage == OpportunityStage.Lost ? 0 : prob,
            ExpectedCloseDate = close, Status = Opportunity.StatusFor(stage), AssignedTo = c.AssignedTo,
            CreatedBy = admin.Id, CreatedDate = (closed ?? now).AddDays(-30), ClosedDate = closed, Source = "Referral"
        };

        db.Opportunities.AddRange(
            O("ERP licence deal", customers[0], 250000, OpportunityStage.Proposal, 60, today.AddDays(30), null),
            O("Annual maintenance", customers[0], 90000, OpportunityStage.Qualification, 20, today.AddDays(45), null),
            O("Fabric supply contract", customers[1], 400000, OpportunityStage.Negotiation, 75, today.AddDays(15), null),
            O("Cold chain upgrade", customers[2], 180000, OpportunityStage.Won, 100, today.AddMonths(-1), now.AddMonths(-1)),
            O("Fleet tracking", customers[3], 220000, OpportunityStage.Won, 100, today.AddMonths(-3), now.AddMonths(-3)),
            O("Dealer software", customers[4], 150000, OpportunityStage.Lost, 0, today.AddMonths(-2), now.AddMonths(-2)),
            O("Showroom CRM", customers[4], 130000, OpportunityStage.Won, 100, today.AddMonths(-5), now.AddMonths(-5)));
        await db.SaveChangesAsync();

        FollowUp F(string subject, FollowUpType type, DateTime date, FollowUpStatus st, int? customerId, int? leadId, string owner) => new()
        {
            Subject = subject, FollowUpType = type, FollowUpDate = date, Status = st, CustomerId = customerId, LeadId = leadId,
            AssignedTo = owner, CreatedBy = admin.Id, CreatedDate = now.AddDays(-7),
            CompletedDate = st == FollowUpStatus.Completed ? now.AddDays(-2) : null
        };

        // Overdue rows are inserted directly on purpose (the service would reject a past date).
        db.FollowUps.AddRange(
            F("Demo call", FollowUpType.Call, today.AddDays(1), FollowUpStatus.Planned, customers[0].CustomerId, null, s1.Id),
            F("Pricing discussion", FollowUpType.Meeting, today.AddDays(-2), FollowUpStatus.Planned, customers[1].CustomerId, null, s1.Id),
            F("Send proposal", FollowUpType.Email, today.AddDays(3), FollowUpStatus.Planned, null, leads[2].LeadId, s2.Id),
            F("Site visit", FollowUpType.Visit, today.AddDays(-3), FollowUpStatus.Completed, customers[2].CustomerId, null, s2.Id),
            F("Renewal reminder", FollowUpType.Call, today.AddDays(-1), FollowUpStatus.Planned, customers[4].CustomerId, null, s3.Id));

        Activity A(ActivityType type, string subject, DateTime date, ActivityStatus st, int? customerId, int? leadId, string owner) => new()
        {
            ActivityType = type, Subject = subject, ActivityDate = date, Status = st, CustomerId = customerId, LeadId = leadId,
            AssignedTo = owner, CreatedBy = admin.Id, CreatedDate = now.AddDays(-5)
        };

        db.Activities.AddRange(
            A(ActivityType.Call, "Intro call", today.AddDays(-4), ActivityStatus.Completed, customers[0].CustomerId, null, s1.Id),
            A(ActivityType.Email, "Shared brochure", today.AddDays(-2), ActivityStatus.Completed, null, leads[1].LeadId, s1.Id),
            A(ActivityType.Meeting, "Requirement workshop", today.AddDays(2), ActivityStatus.Planned, customers[2].CustomerId, null, s2.Id),
            A(ActivityType.Task, "Prepare quote", today.AddDays(1), ActivityStatus.Planned, customers[4].CustomerId, null, s3.Id));

        await db.SaveChangesAsync();
    }

    private static async Task<ApplicationUser> EnsureUser(UserManager<ApplicationUser> users, string email, string name,
        string role, string? managerId, string password)
    {
        var user = await users.FindByEmailAsync(email);
        if (user != null) return user;
        user = new ApplicationUser
        {
            UserName = email, Email = email, EmailConfirmed = true, FullName = name, IsActive = true,
            ManagerId = managerId, CreatedDate = DateTime.UtcNow
        };
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded)
            throw new InvalidOperationException("Seed user creation failed: " + string.Join("; ", result.Errors.Select(e => e.Description)));
        await users.AddToRoleAsync(user, role);
        return user;
    }
}
