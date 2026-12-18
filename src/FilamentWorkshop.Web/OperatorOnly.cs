using FilamentWorkshop.Core.Accounts;
using FilamentWorkshop.Web.Components;
using Microsoft.AspNetCore.Authorization;

namespace FilamentWorkshop.Web;

/// <summary>What a page asks for that only the operator (Betreiber) may reach.</summary>
public sealed class OperatorOnly : IAuthorizationRequirement
{
    public const string Policy = "OperatorOnly";
}

/// <summary>Asks the accounts on every request, so that a handed-over role takes effect at once.</summary>
internal sealed class OperatorOnlyHandler(AccountService accounts) : AuthorizationHandler<OperatorOnly>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, OperatorOnly requirement)
    {
        if (context.User.Identity?.IsAuthenticated == true && await accounts.IsOperatorAsync(context.User.AccountId()))
        {
            context.Succeed(requirement);
        }
    }
}
