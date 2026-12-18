using System.Security.Claims;

namespace FilamentWorkshop.Web.Components;

public static class ClaimsPrincipalExtensions
{
    /// <summary>The account of the signed-in user making the request.</summary>
    public static Guid AccountId(this ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
