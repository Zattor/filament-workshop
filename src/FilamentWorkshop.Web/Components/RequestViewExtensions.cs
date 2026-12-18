using FilamentWorkshop.Core.Requests;

namespace FilamentWorkshop.Web.Components;

public static class RequestViewExtensions
{
    /// <summary>Who the other side of the request is, as the page names them; a deleted account has no name left.</summary>
    public static string OtherName(this RequestView view) => view.OtherUserName ?? "gelöschter Nutzer";
}
