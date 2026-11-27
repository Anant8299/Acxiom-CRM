using AcxiomCRM.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AcxiomCRM.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<Opportunity> Opportunities => Set<Opportunity>();
    public DbSet<FollowUp> FollowUps => Set<FollowUp>();
    public DbSet<Activity> Activities => Set<Activity>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // Enums stored as readable strings.
        builder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(30);
        // SQLite cannot compare/sort decimals natively; store as REAL so filters and ORDER BY work.
        builder.Properties<decimal>().HaveConversion<double>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<ApplicationUser>(e =>
        {
            e.HasOne(u => u.Manager).WithMany().HasForeignKey(u => u.ManagerId);
        });

        b.Entity<Customer>(e =>
        {
            e.HasIndex(c => c.CustomerCode).IsUnique();
            e.HasIndex(c => c.Email).IsUnique().HasFilter("IsDeleted = 0");
            e.HasIndex(c => c.Phone).IsUnique().HasFilter("IsDeleted = 0");
            e.HasIndex(c => c.AssignedTo);
            e.HasIndex(c => c.CustomerName);
            e.HasOne(c => c.AssignedUser).WithMany().HasForeignKey(c => c.AssignedTo);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(c => c.CreatedBy);
            e.HasQueryFilter(c => !c.IsDeleted);
        });

        b.Entity<Lead>(e =>
        {
            e.HasIndex(l => l.LeadCode).IsUnique();
            e.HasIndex(l => l.AssignedTo);
            e.HasOne(l => l.AssignedUser).WithMany().HasForeignKey(l => l.AssignedTo);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(l => l.CreatedBy);
            e.HasOne(l => l.ConvertedCustomer).WithMany().HasForeignKey(l => l.ConvertedCustomerId);
            e.HasOne(l => l.ConvertedOpportunity).WithMany().HasForeignKey(l => l.ConvertedOpportunityId);
            e.HasQueryFilter(l => !l.IsDeleted);
        });

        b.Entity<Opportunity>(e =>
        {
            e.HasIndex(o => o.AssignedTo);
            e.HasOne(o => o.Customer).WithMany(c => c.Opportunities).HasForeignKey(o => o.CustomerId);
            e.HasOne(o => o.Lead).WithMany(l => l.Opportunities).HasForeignKey(o => o.LeadId);
            e.HasOne(o => o.AssignedUser).WithMany().HasForeignKey(o => o.AssignedTo);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(o => o.CreatedBy);
            e.HasQueryFilter(o => !o.IsDeleted);
        });

        b.Entity<FollowUp>(e =>
        {
            e.HasIndex(f => f.AssignedTo);
            e.HasIndex(f => f.FollowUpDate);
            e.HasOne(f => f.Customer).WithMany(c => c.FollowUps).HasForeignKey(f => f.CustomerId);
            e.HasOne(f => f.Lead).WithMany(l => l.FollowUps).HasForeignKey(f => f.LeadId);
            e.HasOne(f => f.Opportunity).WithMany(o => o.FollowUps).HasForeignKey(f => f.OpportunityId);
            e.HasOne(f => f.AssignedUser).WithMany().HasForeignKey(f => f.AssignedTo);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(f => f.CreatedBy);
        });

        b.Entity<Activity>(e =>
        {
            e.HasIndex(a => a.AssignedTo);
            e.HasOne(a => a.Customer).WithMany(c => c.Activities).HasForeignKey(a => a.CustomerId);
            e.HasOne(a => a.Lead).WithMany(l => l.Activities).HasForeignKey(a => a.LeadId);
            e.HasOne(a => a.AssignedUser).WithMany().HasForeignKey(a => a.AssignedTo);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.CreatedBy);
        });

        b.Entity<AuditLog>(e =>
        {
            e.HasIndex(a => a.CreatedDate);
            e.HasIndex(a => a.UserId);
            e.HasIndex(a => a.EntityName);
            e.HasIndex(a => a.Action);
        });

        // Nothing is hard-deleted: every relationship between our own entities is Restrict.
        foreach (var fk in b.Model.GetEntityTypes()
                     .Where(t => t.ClrType.Namespace == typeof(Customer).Namespace)
                     .SelectMany(t => t.GetForeignKeys()))
        {
            fk.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }
}
