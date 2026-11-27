using System.Text.Encodings.Web;
using System.Text.Json;
using AcxiomCRM.Common;
using AcxiomCRM.Models;

namespace AcxiomCRM.ViewModels;

public class AuditLogListQuery : ListQuery
{
    public string? UserId { get; set; }
    public string? UserName { get; set; }
    public string? EntityName { get; set; }
    public string? Action { get; set; }
    public string? Result { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public string? RecordId { get; set; }
}

public class AuditLogIndexViewModel
{
    public AuditLogListQuery Query { get; set; } = new();
    public PagedResult<AuditLog> Result { get; set; } = new();
    public List<UserOption> Users { get; set; } = new();
}

public class AuditLogDetailsViewModel
{
    public AuditLog Log { get; set; } = null!;
    public string? OldPretty => Pretty(Log.OldValue);
    public string? NewPretty => Pretty(Log.NewValue);

    private static readonly JsonSerializerOptions Indented = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>Re-serialize stored JSON with indentation; falls back to the raw text.</summary>
    public static string? Pretty(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            return JsonSerializer.Serialize(doc.RootElement, Indented);
        }
        catch (JsonException)
        {
            return json;
        }
    }
}
