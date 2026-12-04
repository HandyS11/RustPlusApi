namespace RustPlusApi.Data;

/// <summary>In-game time and day/night cycle parameters returned by <c>GetTimeAsync</c>.</summary>
public sealed record TimeInfo
{
    /// <summary>Real-time length of a full in-game day, in minutes.</summary>
    public float DayLengthMinutes { get; init; }

    /// <summary>Multiplier that controls how fast in-game time advances relative to real time.</summary>
    public float TimeScale { get; init; }

    /// <summary>In-game hour at which the sun rises (0–24 scale).</summary>
    public float Sunrise { get; init; }

    /// <summary>In-game hour at which the sun sets (0–24 scale).</summary>
    public float Sunset { get; init; }

    /// <summary>Current in-game time of day (0–24 scale).</summary>
    public float Time { get; init; }

    /// <summary>In-game calendar year, or <see langword="null"/> if the server is too old to report it.</summary>
    public int? Year { get; init; }

    /// <summary>
    /// In-game calendar month (1–12), or <see langword="null"/> if the server is too old to report it.
    /// </summary>
    public int? Month { get; init; }

    /// <summary>
    /// In-game calendar day of the month, or <see langword="null"/> if the server is too old to report it.
    /// </summary>
    public int? Day { get; init; }

    /// <summary>
    /// The in-game date and time of day (<see cref="Year"/>, <see cref="Month"/>, <see cref="Day"/>
    /// and <see cref="Time"/> combined), with <see cref="DateTimeKind.Unspecified"/> because it is the
    /// game's own clock. <see langword="null"/> when the server does not report the date or the parts
    /// do not form a valid date.
    /// </summary>
    public DateTime? GameDateTime
    {
        get
        {
            // The hour check is negated rather than inverted so that NaN, which compares false against
            // everything, fails it too.
            if (Year is not { } year || Month is not { } month || Day is not { } day || !IsValidDate(year, month, day)
                || !(Time is >= 0f and <= 24f))
            {
                return null;
            }

            var date = new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Unspecified);
            // Ticks rather than TimeSpan.FromHours, which .NET Framework rounds to the millisecond and
            // .NET (Core) does not: both builds of the library must produce the same instant.
            var timeOfDay = (long)Math.Round(Time * (double)TimeSpan.TicksPerHour);
            // Hour 24 rolls into the next day, which does not exist after 9999-12-31.
            return timeOfDay <= DateTime.MaxValue.Ticks - date.Ticks ? date.AddTicks(timeOfDay) : null;
        }
    }

    private static bool IsValidDate(int year, int month, int day) =>
        year is >= 1 and <= 9999 && month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month);
}
