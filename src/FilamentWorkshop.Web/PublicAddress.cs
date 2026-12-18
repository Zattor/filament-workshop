namespace FilamentWorkshop.Web;

/// <summary>The address friends reach the instance at; links the instance hands out are built from it.</summary>
public sealed record PublicAddress(Uri Url)
{
    /// <summary>The link an invited person opens to redeem the invitation with this token.</summary>
    public string InvitationLink(string token) => $"{Url.ToString().TrimEnd('/')}/invitation/{token}";
}
