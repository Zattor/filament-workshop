using FilamentWorkshop.Tests.Support;

namespace FilamentWorkshop.Tests;

public class DateAndTimeTests
{
    private static readonly DateTimeOffset HalfAnHourBeforeMidnightUtc = new(2026, 12, 31, 23, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task Dates_are_written_in_German_whatever_language_the_browser_asks_for()
    {
        await using var instance = TestInstance.Start(now: new DateTimeOffset(2026, 12, 31, 12, 0, 0, TimeSpan.Zero));

        var page = await (await instance.SignInOperatorAsync(acceptLanguage: "en-US")).GetAsync("/more");

        Assert.Equal("Donnerstag, 31. Dezember 2026", page.Text("time"));
    }

    [Fact]
    public async Task The_instance_lives_in_the_time_zone_of_Berlin_unless_configured_otherwise()
    {
        await using var instance = TestInstance.Start(now: HalfAnHourBeforeMidnightUtc);

        var page = await (await instance.SignInOperatorAsync()).GetAsync("/more");

        Assert.Equal("Freitag, 1. Januar 2027", page.Text("time"));
    }

    [Fact]
    public async Task The_time_zone_of_the_instance_is_configurable()
    {
        await using var instance = TestInstance.Start(now: HalfAnHourBeforeMidnightUtc, timeZone: "America/New_York");

        var page = await (await instance.SignInOperatorAsync()).GetAsync("/more");

        Assert.Equal("Donnerstag, 31. Dezember 2026", page.Text("time"));
    }

    [Fact]
    public async Task The_instance_follows_its_clock()
    {
        await using var instance = TestInstance.Start(now: new DateTimeOffset(2026, 12, 31, 12, 0, 0, TimeSpan.Zero));
        instance.Clock.Advance(TimeSpan.FromDays(1));

        var page = await (await instance.SignInOperatorAsync()).GetAsync("/more");

        Assert.Equal("Freitag, 1. Januar 2027", page.Text("time"));
    }
}
