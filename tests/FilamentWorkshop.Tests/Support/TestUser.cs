namespace FilamentWorkshop.Tests.Support;

/// <summary>What a person taking part in a test typed when redeeming their invitation.</summary>
public sealed record TestUser(string UserName, string Email, string Password)
{
    public static readonly TestUser Anna = Named("anna");
    public static readonly TestUser Ben = Named("ben");

    public static TestUser Named(string userName) => new(userName, $"{userName}@example.org", $"{userName}-geheim-123");
}
