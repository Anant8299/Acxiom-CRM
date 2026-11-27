using System.Security.Claims;
using AcxiomCRM.Common;

namespace AcxiomCRM.Services;

public interface ICurrentUser
{
    string? UserId { get; }
    string? UserName { get; }
    string? Role { get; }
    string? IpAddress { get; }
    bool IsAdmin { get; }
    bool IsManager { get; }
    bool IsSalesExecutive { get; }
}

public class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _http;
    public CurrentUser(IHttpContextAccessor http) => _http = http;

    private ClaimsPrincipal? Principal => _http.HttpContext?.User;

    public string? UserId => Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
    public string? UserName => Principal?.Identity?.Name;
    public string? Role => Principal?.FindFirstValue(ClaimTypes.Role);
    public string? IpAddress => _http.HttpContext?.Connection.RemoteIpAddress?.ToString();
    public bool IsAdmin => Principal?.IsInRole(Roles.Admin) == true;
    public bool IsManager => Principal?.IsInRole(Roles.Manager) == true;
    public bool IsSalesExecutive => Principal?.IsInRole(Roles.SalesExecutive) == true;
}
