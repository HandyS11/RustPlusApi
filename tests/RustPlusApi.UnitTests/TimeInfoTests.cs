using RustPlusApi.Data;
using RustPlusApi.Extensions;
using RustPlusContracts;
using Xunit;

namespace RustPlusApi.UnitTests;

/// <summary>
/// Locks the in-game calendar fields of <see cref="TimeInfo"/> (server build 27096015) and the
/// <see cref="TimeInfo.GameDateTime"/> that combines them with the hour of day.
/// </summary>
public class TimeInfoTests
{
    [Fact]
    public void ToTimeInfo_MapsCalendarDate()
    {
        var time = new AppTime
        {
            DayLengthMinutes = 60f,
            TimeScale = 1f,
            Sunrise = 7f,
            Sunset = 20f,
            Time = 12.5f,
            Year = 2026,
            Month = 12,
            Day = 4
        };

        var model = time.ToTimeInfo();

        Assert.Equal(2026, model.Year);
        Assert.Equal(12, model.Month);
        Assert.Equal(4, model.Day);
        Assert.Equal(new DateTime(2026, 12, 4, 12, 30, 0, DateTimeKind.Unspecified), model.GameDateTime);
    }

    [Fact]
    public void ToTimeInfo_AbsentCalendarDate_IsNull()
    {
        // year/month/day arrived in server build 27096015; an older server omits them, and that
        // must map to null rather than a fabricated 0.
        var time = new AppTime
        {
            DayLengthMinutes = 60f,
            TimeScale = 1f,
            Sunrise = 7f,
            Sunset = 20f,
            Time = 12.5f
        };

        var model = time.ToTimeInfo();

        Assert.Null(model.Year);
        Assert.Null(model.Month);
        Assert.Null(model.Day);
        Assert.Null(model.GameDateTime);
    }

    [Fact]
    public void ToTimeInfo_PresentZeroCalendarFields_StayZero()
    {
        // An explicit 0 on the wire is a value the server sent, not "not reported".
        var time = new AppTime
        {
            Time = 12.5f, Year = 0, Month = 0, Day = 0
        };
        Assert.True(time.ShouldSerializeYear());

        var model = time.ToTimeInfo();

        Assert.Equal(0, model.Year);
        Assert.Equal(0, model.Month);
        Assert.Equal(0, model.Day);
        Assert.Null(model.GameDateTime);
    }

    [Fact]
    public void GameDateTime_CombinesCalendarDateWithHourOfDay()
    {
        var info = new TimeInfo
        {
            Year = 2026, Month = 12, Day = 4, Time = 13.5f
        };

        Assert.Equal(new DateTime(2026, 12, 4, 13, 30, 0, DateTimeKind.Unspecified), info.GameDateTime);
    }

    [Fact]
    public void GameDateTime_HasNoTimeZone()
    {
        // It is the game's clock: neither UTC nor the caller's local time.
        var info = new TimeInfo
        {
            Year = 2026, Month = 12, Day = 4, Time = 13.5f
        };

        Assert.Equal(DateTimeKind.Unspecified, info.GameDateTime!.Value.Kind);
    }

    [Fact]
    public void GameDateTime_KeepsSubMillisecondPrecision()
    {
        // Built from ticks rather than TimeSpan.FromHours, which .NET Framework rounds to the
        // millisecond: both builds of the library must agree on the same instant.
        var info = new TimeInfo
        {
            Year = 2026, Month = 1, Day = 1, Time = 6.123456f
        };

        Assert.Equal(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Unspecified).AddTicks(220_444_416_046L),
            info.GameDateTime);
    }

    [Fact]
    public void GameDateTime_HourTwentyFour_RollsToNextMidnight()
    {
        var info = new TimeInfo
        {
            Year = 2026, Month = 12, Day = 31, Time = 24f
        };

        Assert.Equal(new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Unspecified), info.GameDateTime);
    }

    [Theory]
    [InlineData(1, 1, 1, 0f)]
    [InlineData(9999, 12, 31, 23.5f)]
    [InlineData(2028, 2, 29, 12f)]
    public void GameDateTime_BoundaryDates_AreValid(int year, int month, int day, float time)
    {
        var info = new TimeInfo
        {
            Year = year, Month = month, Day = day, Time = time
        };

        Assert.Equal(new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Unspecified).AddHours(time),
            info.GameDateTime);
    }

    [Theory]
    [InlineData(null, 12, 4, 12f)]
    [InlineData(2026, null, 4, 12f)]
    [InlineData(2026, 12, null, 12f)]
    [InlineData(0, 12, 4, 12f)]
    [InlineData(10000, 12, 4, 12f)]
    [InlineData(2026, 0, 4, 12f)]
    [InlineData(2026, 13, 4, 12f)]
    [InlineData(2026, 12, 0, 12f)]
    [InlineData(2026, 2, 29, 12f)] // 2026 is not a leap year
    [InlineData(2026, 12, 4, -0.5f)]
    [InlineData(2026, 12, 4, 24.5f)]
    [InlineData(2026, 12, 4, float.NaN)]
    [InlineData(9999, 12, 31, 24f)] // midnight after 9999-12-31 is past DateTime.MaxValue
    public void GameDateTime_MissingOrInvalidParts_IsNull(int? year, int? month, int? day, float time)
    {
        var info = new TimeInfo
        {
            Year = year, Month = month, Day = day, Time = time
        };

        Assert.Null(info.GameDateTime);
    }
}
