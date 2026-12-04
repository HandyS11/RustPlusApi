using RustPlusApi.Data;
using RustPlusContracts;

namespace RustPlusApi.Extensions;

/// <summary>Mapping extensions from protobuf server-info messages to model types.</summary>
public static class AppInfoToModel
{
    /// <summary>The last second <see cref="DateTimeOffset"/> can represent: 9999-12-31T23:59:59Z.</summary>
    private const long MaxUnixSeconds = 253_402_300_799L;

    /// <summary>Maps an <see cref="AppInfo"/> to a <see cref="ServerInfo"/>.</summary>
    /// <param name="appInfo">The protobuf server info response.</param>
    public static ServerInfo ToServerInfo(this AppInfo appInfo)
    {
        return new ServerInfo
        {
            Name = appInfo.Name,
            HeaderImage = appInfo.HeaderImage,
            Url = appInfo.Url,
            Map = appInfo.Map,
            MapSize = appInfo.MapSize,
            WipeTime = DateTimeOffset.FromUnixTimeSeconds(appInfo.WipeTime).UtcDateTime,
            PlayerCount = appInfo.Players,
            MaxPlayerCount = appInfo.MaxPlayers,
            QueuedPlayerCount = appInfo.QueuedPlayers,
            Seed = appInfo.Seed,
            Salt = appInfo.Salt,
            LogoImage = appInfo.LogoImage,
            Nexus = appInfo.Nexus,
            NexusId = appInfo.ShouldSerializeNexusId() ? appInfo.NexusId : null,
            NexusZone = appInfo.NexusZone,
            CamerasEnabled = appInfo.ShouldSerializeCamerasEnabled() ? appInfo.CamerasEnabled : null,
            LevelUrl = NullIfEmpty(appInfo.LevelUrl),
            MapImageUrl = NullIfEmpty(appInfo.MapImageUrl),
            Changeset = NullIfEmpty(appInfo.Changeset),
            Branch = NullIfEmpty(appInfo.Branch),
            BuildDate = ToBuildDate(appInfo.BuildDate)
        };
    }

    /// <summary>
    /// Maps blank to <see langword="null"/>. The server sends <c>""</c> for the map URLs when it hides its
    /// map and for the build fields when it has no build info, and an older server omits them (read back
    /// as <c>""</c>): either way, "not available".
    /// </summary>
    /// <param name="value">The string as read from the protobuf message.</param>
    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;

    /// <summary>
    /// Maps the build timestamp (Unix seconds) to UTC. <c>0</c> is what the server sends when it has no
    /// build info; anything outside <see cref="DateTimeOffset"/>'s range would make
    /// <see cref="DateTimeOffset.FromUnixTimeSeconds"/> throw out of the mapper, so it maps to
    /// <see langword="null"/> as well.
    /// </summary>
    /// <param name="unixSeconds">The build timestamp, in seconds since the Unix epoch.</param>
    private static DateTime? ToBuildDate(long unixSeconds) =>
        unixSeconds is > 0 and <= MaxUnixSeconds
            ? DateTimeOffset.FromUnixTimeSeconds(unixSeconds).UtcDateTime
            : null;
}
