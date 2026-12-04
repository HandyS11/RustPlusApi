namespace RustPlusApi.Data;

/// <summary>Server metadata returned by <c>GetInfoAsync</c>.</summary>
public sealed record ServerInfo
{
    /// <summary>Display name of the server.</summary>
    public string? Name { get; init; }

    /// <summary>URL of the server's header/banner image.</summary>
    public string? HeaderImage { get; init; }

    /// <summary>URL of the server's website or information page.</summary>
    public string? Url { get; init; }

    /// <summary>Map procedural seed name (e.g. <c>Barren</c>, <c>HapisIsland</c>, or the seed number).</summary>
    public string? Map { get; init; }

    /// <summary>Size of the map in game units.</summary>
    public uint? MapSize { get; init; }

    /// <summary>UTC time of the last forced wipe.</summary>
    public DateTime? WipeTime { get; init; }

    /// <summary>Number of players currently connected.</summary>
    public uint? PlayerCount { get; init; }

    /// <summary>Maximum number of players the server allows.</summary>
    public uint? MaxPlayerCount { get; init; }

    /// <summary>Number of players currently in the connection queue.</summary>
    public uint? QueuedPlayerCount { get; init; }

    /// <summary>Procedural map generation seed.</summary>
    public uint? Seed { get; init; }

    /// <summary>Procedural map generation salt.</summary>
    public uint? Salt { get; init; }

    /// <summary>URL of the server's logo image.</summary>
    public string? LogoImage { get; init; }

    /// <summary>Nexus cluster identifier, if the server participates in a Nexus.</summary>
    public string? Nexus { get; init; }

    /// <summary>Numeric Nexus identifier, if the server participates in a Nexus.</summary>
    public int? NexusId { get; init; }

    /// <summary>Zone identifier within the Nexus cluster.</summary>
    public string? NexusZone { get; init; }

    /// <summary>
    /// Whether the server allows CCTV camera access through the companion app, or
    /// <see langword="null"/> if the server is too old to report it.
    /// </summary>
    public bool? CamerasEnabled { get; init; }

    /// <summary>
    /// URL of the server's custom map file, or <see langword="null"/> if the server runs a procedural
    /// map, hides its map (map disabled or fog of war), or is too old to report it.
    /// </summary>
    public string? LevelUrl { get; init; }

    /// <summary>
    /// URL of the server's rendered map image, or <see langword="null"/> if the server hides its map
    /// (map disabled or fog of war), has not uploaded one, or is too old to report it.
    /// </summary>
    public string? MapImageUrl { get; init; }

    /// <summary>
    /// Source-control change id the server was built from, or <see langword="null"/> if the server
    /// has no build information or is too old to report it.
    /// </summary>
    public string? Changeset { get; init; }

    /// <summary>
    /// Source-control branch the server was built from (e.g. <c>main</c>, <c>staging</c>), or
    /// <see langword="null"/> if the server has no build information or is too old to report it.
    /// </summary>
    public string? Branch { get; init; }

    /// <summary>
    /// UTC time the server was built, or <see langword="null"/> if the server has no build
    /// information or is too old to report it.
    /// </summary>
    public DateTime? BuildDate { get; init; }
}
