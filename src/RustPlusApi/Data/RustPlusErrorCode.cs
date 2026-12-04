namespace RustPlusApi.Data;

/// <summary>
/// Machine-readable Rust+ server error identifiers, parsed from the raw error string so consumers
/// can branch on failure type without string comparisons. The raw identifier always remains
/// available on <see cref="ErrorMessage.Message"/>; unrecognized identifiers map to <see cref="Unknown"/>.
/// The numeric values are part of the public contract: append new members, never renumber.
/// </summary>
public enum RustPlusErrorCode
{
    /// <summary>The server returned an identifier this library does not recognize (or none at all);
    /// inspect <see cref="ErrorMessage.Message"/> for the raw value.</summary>
    Unknown = 0,

    /// <summary><c>server_error</c> — the server failed to process the request.</summary>
    ServerError = 1,

    /// <summary><c>banned</c> — the player is banned from the server.</summary>
    Banned = 2,

    /// <summary><c>rate_limit</c> — the request was throttled; retry later.</summary>
    RateLimit = 3,

    /// <summary><c>not_found</c> — the requested entity or resource does not exist.</summary>
    NotFound = 4,

    /// <summary><c>wrong_type</c> — the entity exists but is not of the requested kind.</summary>
    WrongType = 5,

    /// <summary><c>no_team</c> — the player is not in a team.</summary>
    NoTeam = 6,

    /// <summary><c>no_clan</c> — the player is not in a clan.</summary>
    NoClan = 7,

    /// <summary><c>no_map</c> — the server has no map image available.</summary>
    NoMap = 8,

    /// <summary><c>access_denied</c> — the player token does not grant access to this resource. A camera
    /// subscribe gets it for a monument's fixed CCTV camera, which the companion app may not view.</summary>
    AccessDenied = 9,

    /// <summary><c>message_not_sent</c> — the team chat message was rejected.</summary>
    MessageNotSent = 10,

    /// <summary><c>too_many_subscribers</c> — the entity has reached its subscription limit.</summary>
    TooManySubscribers = 11,

    /// <summary><c>not_enabled</c> — the requested feature is disabled on this server.</summary>
    NotEnabled = 12,

    /// <summary><c>no_player</c> — the server cannot find the paired player's character, awake or
    /// asleep. Since build 27096015 a camera subscribe checks this before looking the camera up; a
    /// missing or destroyed camera is <see cref="NotFound"/>. (Older servers were seen returning it for
    /// a destroyed camera in June 2026.)</summary>
    NoPlayer = 13,

    /// <summary>Client-side: the action is not supported by the target device, so the request
    /// was never sent. Raised by capability-gated helpers (e.g. <c>CameraController.ZoomAsync</c>
    /// on a non-PTZ camera) — the live server acknowledges unsupported camera inputs with
    /// success while silently ignoring them, so this is the only feedback available.</summary>
    NotSupported = 14,

    /// <summary>Client-side: the server replied successfully but this library failed to map the
    /// payload (e.g. reading an alarm through <c>GetSmartSwitchInfoAsync</c> — the server answers
    /// with the entity's actual type). <see cref="ErrorMessage.Message"/> carries the mapper's
    /// exception message.</summary>
    ClientMappingFailed = 15,

    /// <summary><c>update_app</c> — the server needs a newer camera protocol than the one requested:
    /// a camera subscribe asked for a view version the server no longer serves (below 1 since server
    /// build 27096015).</summary>
    UpdateApp = 16,

    /// <summary><c>player_online</c> — cameras can only be viewed while the paired player is not in
    /// game; a camera subscribe sent while they are connected is refused.</summary>
    PlayerOnline = 17,

    /// <summary><c>invalid_id</c> — a camera subscribe was sent without a camera identifier.</summary>
    InvalidId = 18,
}
