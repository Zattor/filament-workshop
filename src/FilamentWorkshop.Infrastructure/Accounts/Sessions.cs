using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace FilamentWorkshop.Infrastructure.Accounts;

internal static class Sessions
{
    /// <summary>
    /// Checks on every request that the session still belongs to its account as it is now. A session
    /// issued before the password changed, or for an account that is gone, ends here and at once,
    /// not after the interval Identity would otherwise wait between two checks.
    /// </summary>
    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var signIn = context.HttpContext.RequestServices.GetRequiredService<SignInManager<AppUser>>();
        if (await signIn.ValidateSecurityStampAsync(context.Principal) is null)
        {
            context.RejectPrincipal();
            await signIn.SignOutAsync();
        }
    }
}
