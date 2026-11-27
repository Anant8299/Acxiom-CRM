using System.Text.Json;
using System.Text.Json.Serialization;
using AcxiomCRM.Data;
using AcxiomCRM.Models;
using Microsoft.EntityFrameworkCore;

namespace AcxiomCRM.Services;

public class AuditService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        ReferenceHandler = ReferenceHandler.IgnoreCycles,
        Converters = { new JsonStringEnumConverter() },
        WriteIndented = false
    };

    private readonly ApplicationDbContext _db;
    private readonly ICurrentUser _user;

    public AuditService(ApplicationDbContext db, ICurrentUser user)
    {
        _db = db;
        _user = user;
    }

    /// <summary>Append one audit row. Pass view models / DTOs (never entities or secrets) as old/new values.</summary>
    public async Task LogAsync(string action, string entityName, string? recordId,
        object? oldValue = null, object? newValue = null, string result = "Success",
        string? userIdOverride = null, string? userNameOverride = null)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            UserId = userIdOverride ?? _user.UserId,
            UserName = userNameOverride ?? _user.UserName,
            Action = action,
            EntityName = entityName,
            RecordId = recordId,
            OldValue = oldValue == null ? null : Serialize(oldValue),
            NewValue = newValue == null ? null : Serialize(newValue),
            Result = result,
            CreatedDate = DateTime.UtcNow,
            IpAddress = _user.IpAddress
        });
        await _db.SaveChangesAsync();
    }

    /// <summary>History rows for one record (newest first), shown on details pages to Admin/Manager.</summary>
    public Task<List<AuditLog>> GetHistoryAsync(string entityName, string recordId) =>
        _db.AuditLogs.AsNoTracking()
            .Where(a => a.EntityName == entityName && a.RecordId == recordId)
            .OrderByDescending(a => a.CreatedDate).Take(50).ToListAsync();

    private static string Serialize(object value) =>
        value is string s ? JsonSerializer.Serialize(new { Info = s }, JsonOptions) : JsonSerializer.Serialize(value, value.GetType(), JsonOptions);
}
