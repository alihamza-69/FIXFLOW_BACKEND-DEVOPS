using System.Security.Claims;
using FixFlow.Domain.Enums;

namespace FixFlow.API.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal user)
    {
        var value = user.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? throw new UnauthorizedAccessException("User ID claim is missing.");
        return Guid.Parse(value);
    }

    public static UserRole GetUserRole(this ClaimsPrincipal user)
    {
        var value = user.FindFirstValue(ClaimTypes.Role)
                    ?? throw new UnauthorizedAccessException("User role claim is missing.");
        return Enum.Parse<UserRole>(value, ignoreCase: true);
    }
}
