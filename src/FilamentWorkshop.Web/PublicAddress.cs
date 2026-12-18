namespace FilamentWorkshop.Web;

/// <summary>The address friends reach the instance at; links the instance hands out are built from it.</summary>
public sealed record PublicAddress(Uri Url)
{
    /// <summary>The link an invited person opens to redeem the invitation with this token.</summary>
    public string InvitationLink(string token) => $"{Root}/invitation/{token}";

    /// <summary>The link that lets its holder set a new password with this token.</summary>
    public string PasswordResetLink(string token) => $"{Root}/password-reset/{token}";

    private string Root => Url.ToString().TrimEnd('/');
}
