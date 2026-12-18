using Microsoft.AspNetCore.Identity;

namespace FilamentWorkshop.Infrastructure.Accounts;

/// <summary>The account as ASP.NET Core Identity sees it.</summary>
public sealed class AppUser : IdentityUser<Guid>
{
    /// <summary>True for the one operator (Betreiber) of the instance.</summary>
    public bool IsOperator { get; set; }
}
