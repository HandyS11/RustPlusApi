using RustPlusContracts;
using Xunit;

namespace RustPlusApi.UnitTests;

/// <summary>
/// Covers <see cref="RustPlus.ParseNotification"/>:
/// - the null-broadcast guard
/// - every event's no-subscriber (event == null) false-branch
/// - <see cref="RustPlusSocket.IsError(RustPlusContracts.AppMessage)"/> Broadcast-set path
/// - <see cref="RustPlusSocket.GetErrorMessage(RustPlusContracts.AppMessage)"/> no-error fallback path
/// - <see cref="RustPlusSocket.Dispose()"/> already-cancelled token path
/// </summary>
public class RustPlusParseNotificationTests
{
    // ── null guard ────────────────────────────────────────────────────────────

    [Fact]
    public void ParseNotification_NullBroadcast_DoesNothing()
    {
        using var sut = new TestRustPlus();

        var ex = Record.Exception(() => sut.Feed(null));

        Assert.Null(ex);
    }

    // ── no-subscriber false-branches (?.Invoke with no handler attached) ─────

    [Fact]
    public void SmartSwitch_WithSubscriber_InvokesHandler()
    {
        using var sut = new TestRustPlus();
        RustPlusApi.Data.Events.SmartDeviceEventArg? captured = null;
        sut.OnSmartDeviceTriggered += (_, e) => captured = e;

        var broadcast = new AppBroadcast
        {
            EntityChanged = new AppEntityChanged
            {
                EntityId = 42,
                Payload = new AppEntityPayload
                {
                    Value = true, Capacity = 0
                }
            }
        };

        sut.Feed(broadcast);

        Assert.NotNull(captured);
        Assert.Equal(42u, captured!.Id);
        Assert.True(captured.IsActive);
    }

    [Fact]
    public void SmartSwitch_NoSubscriber_DoesNotThrow()
    {
        using var sut = new TestRustPlus();
        // OnSmartDeviceTriggered intentionally NOT subscribed

        var broadcast = new AppBroadcast
        {
            EntityChanged = new AppEntityChanged
            {
                EntityId = 1,
                Payload = new AppEntityPayload
                {
                    Value = true, Capacity = 0
                }
            }
        };

        var ex = Record.Exception(() => sut.Feed(broadcast));
        Assert.Null(ex);
    }

    [Fact]
    public void StorageMonitor_NoSubscriber_DoesNotThrow()
    {
        using var sut = new TestRustPlus();
        // OnStorageMonitorTriggered intentionally NOT subscribed

        var broadcast = new AppBroadcast
        {
            EntityChanged = new AppEntityChanged
            {
                EntityId = 2,
                Payload = new AppEntityPayload
                {
                    Value = false, Capacity = 48
                } // Capacity != 0 → storage monitor
            }
        };

        var ex = Record.Exception(() => sut.Feed(broadcast));
        Assert.Null(ex);
    }

    [Fact]
    public void TeamMessage_NoSubscriber_DoesNotThrow()
    {
        using var sut = new TestRustPlus();
        // OnTeamChatReceived intentionally NOT subscribed

        var broadcast = new AppBroadcast
        {
            TeamMessage = new AppNewTeamMessage
            {
                Message = new AppTeamMessage
                {
                    SteamId = 76561198000000001,
                    Name = "Alice",
                    Message = "hello",
                    Color = "#FFFFFF",
                    Time = 1_700_000_000
                }
            }
        };

        var ex = Record.Exception(() => sut.Feed(broadcast));
        Assert.Null(ex);
    }

    [Fact]
    public void TeamChanged_WithSubscriber_InvokesHandler()
    {
        using var sut = new TestRustPlus();
        RustPlusApi.Data.Events.TeamChangedEventArg? captured = null;
        sut.OnTeamChanged += (_, e) => captured = e;

        var broadcast = new AppBroadcast
        {
            TeamChanged = new AppTeamChanged
            {
                PlayerId = 76561198000000001,
                TeamInfo = new AppTeamInfo
                {
                    LeaderSteamId = 76561198000000001,
                    Members =
                    {
                        new AppTeamInfo.Member
                        {
                            SteamId = 76561198000000001, Name = "Leader"
                        }
                    }
                }
            }
        };

        sut.Feed(broadcast);

        Assert.NotNull(captured);
        Assert.Equal(76561198000000001ul, captured!.PlayerId);
        Assert.NotNull(captured.TeamInfo);
        Assert.Equal(76561198000000001ul, captured.TeamInfo!.LeaderSteamId);
        Assert.Single(captured.TeamInfo.Members!);
    }

    [Fact]
    public void TeamChanged_NoSubscriber_DoesNotThrow()
    {
        using var sut = new TestRustPlus();
        // OnTeamChanged intentionally NOT subscribed

        var broadcast = new AppBroadcast
        {
            TeamChanged = new AppTeamChanged
            {
                PlayerId = 76561198000000001,
                TeamInfo = new AppTeamInfo
                {
                    LeaderSteamId = 76561198000000001
                }
            }
        };

        var ex = Record.Exception(() => sut.Feed(broadcast));
        Assert.Null(ex);
    }

    [Fact]
    public void ClanMessage_NoSubscriber_DoesNotThrow()
    {
        using var sut = new TestRustPlus();
        // OnClanChatReceived intentionally NOT subscribed

        var broadcast = new AppBroadcast
        {
            ClanMessage = new AppNewClanMessage
            {
                ClanId = 42,
                Message = new AppClanMessage
                {
                    SteamId = 76561198000000001, Name = "Bob", Message = "clan chat", Time = 1_700_000_000
                }
            }
        };

        var ex = Record.Exception(() => sut.Feed(broadcast));
        Assert.Null(ex);
    }

    [Fact]
    public void ClanChanged_NoSubscriber_DoesNotThrow()
    {
        using var sut = new TestRustPlus();
        // OnClanChanged intentionally NOT subscribed

        var broadcast = new AppBroadcast
        {
            ClanChanged = new AppClanChanged
            {
                ClanInfo = new ClanInfo
                {
                    ClanId = 1, Name = "TestClan"
                }
            }
        };

        var ex = Record.Exception(() => sut.Feed(broadcast));
        Assert.Null(ex);
    }

    [Fact]
    public void CameraRays_NoSubscriber_DoesNotThrow()
    {
        using var sut = new TestRustPlus();
        // OnCameraRaysReceived intentionally NOT subscribed

        var broadcast = new AppBroadcast
        {
            CameraRays = new AppCameraRays
            {
                VerticalFov = 65f, SampleOffset = 0, RayData = [0, 1, 2], Distance = 50f
            }
        };

        var ex = Record.Exception(() => sut.Feed(broadcast));
        Assert.Null(ex);
    }

    [Fact]
    public void CameraView_WithSubscriber_RaisesOnCameraViewReceived()
    {
        using var sut = new TestRustPlus();
        RustPlusApi.Data.Events.CameraViewEventArg? captured = null;
        sut.OnCameraViewReceived += (_, e) => captured = e;

        sut.Feed(MockServer.MockResponses.CameraViewBroadcast());

        Assert.NotNull(captured);
        Assert.True(captured.IsFullSnapshot);
        Assert.Equal(2, captured.Entities.Count);
    }

    [Fact]
    public void CameraView_NoSubscriber_DoesNotThrow()
    {
        using var sut = new TestRustPlus();
        // OnCameraViewReceived intentionally NOT subscribed

        var ex = Record.Exception(() => sut.Feed(MockServer.MockResponses.CameraViewBroadcast()));
        Assert.Null(ex);
    }

    [Fact]
    public void EntityChanged_WithRawSubscriber_InvokesOnEntityChanged()
    {
        using var sut = new TestRustPlus();
        RustPlusApi.Data.Events.EntityChangedEventArg? captured = null;
        sut.OnEntityChanged += (_, e) => captured = e;

        sut.Feed(new AppBroadcast
        {
            EntityChanged = new AppEntityChanged
            {
                EntityId = 42,
                Payload = new AppEntityPayload
                {
                    Value = true
                }
            }
        });

        Assert.NotNull(captured);
        Assert.Equal(42u, captured!.Id);
        Assert.True(captured.Value);
    }

    // ── IsError: message with Broadcast set → returns false ──────────────────

    [Fact]
    public void IsError_WhenBroadcastIsSet_ReturnsFalse()
    {
        var message = new AppMessage
        {
            Broadcast = new AppBroadcast
            {
                TeamMessage = new AppNewTeamMessage()
            }
        };

        var result = TestRustPlus.CallIsError(message);

        Assert.False(result);
    }

    // ── GetErrorMessage: non-error response → "unknown-error" fallback ───────

    [Fact]
    public void GetErrorMessage_WhenNoError_ReturnsUnknownError()
    {
        var message = new AppMessage
        {
            Response = new AppResponse
            {
                Seq = 1, Success = new AppSuccess()
                // Error is null
            }
        };

        var result = TestRustPlus.CallGetErrorMessage(message);

        Assert.Equal("unknown-error", result);
    }

    // ── Dispose: calling Dispose after cancel → no throw ─────────────────────

    [Fact]
    public void Dispose_WhenAlreadyCancelled_DoesNotThrow()
    {
        var sut = new TestRustPlus();
        // First dispose cancels the token
        sut.Dispose();
        // Second dispose: token is already cancelled — hits the false branch of
        // `if (!_cancellationTokenSource.IsCancellationRequested)`
        var ex = Record.Exception(sut.Dispose);
        Assert.Null(ex);
    }

    private static RoutingCapture Route(AppEntityPayload payload)
    {
        using var sut = new TestRustPlus();
        var capture = new RoutingCapture();
        sut.OnEntityChanged += (_, e) => capture.Raw = e;
        sut.OnSmartDeviceTriggered += (_, e) => capture.Smart = e;
        sut.OnStorageMonitorTriggered += (_, e) => capture.Storage = e;

        sut.Feed(new AppBroadcast
        {
            EntityChanged = new AppEntityChanged
            {
                EntityId = 42, Payload = payload
            }
        });

        return capture;
    }

    [Fact]
    public void EntityChanged_ItemsOnly_RoutesToStorageMonitor()
    {
        var capture = Route(new AppEntityPayload
        {
            Items =
            {
                new AppEntityPayload.Item
                {
                    ItemId = 1, Quantity = 1, ItemIsBlueprint = false
                }
            }
        });

        Assert.NotNull(capture.Storage);
        Assert.Null(capture.Smart);
        Assert.NotNull(capture.Raw);
    }

    [Fact]
    public void EntityChanged_CapacityOnly_RoutesToStorageMonitor()
    {
        var capture = Route(new AppEntityPayload
        {
            Capacity = 48
        });

        Assert.NotNull(capture.Storage);
        Assert.Null(capture.Smart);
        Assert.NotNull(capture.Raw);
    }

    [Fact]
    public void EntityChanged_ProtectionOnly_RoutesToStorageMonitor()
    {
        var capture = Route(new AppEntityPayload
        {
            HasProtection = true
        });

        Assert.NotNull(capture.Storage);
        Assert.Null(capture.Smart);
        Assert.NotNull(capture.Raw);
    }

    [Fact]
    public void EntityChanged_ValueOnly_RoutesToSmartDevice()
    {
        var capture = Route(new AppEntityPayload
        {
            Value = true
        });

        Assert.NotNull(capture.Smart);
        Assert.Null(capture.Storage);
        Assert.NotNull(capture.Raw);
    }

    [Fact]
    public void EntityChanged_StorageShapedValueTrueWithoutItems_SuppressedFromConvenienceEvents()
    {
        // A storage broadcast with value == true carries no contents snapshot; surfacing it through
        // OnStorageMonitorTriggered would wipe consumer-tracked contents (rustplusplus skips these).
        var capture = Route(new AppEntityPayload
        {
            Value = true, Capacity = 48
        });

        Assert.Null(capture.Storage);
        Assert.Null(capture.Smart);
        Assert.NotNull(capture.Raw);
    }

    [Fact]
    public void EntityChanged_StorageShapedValueTrueWithItems_RoutesToStorageMonitor()
    {
        var capture = Route(new AppEntityPayload
        {
            Value = true,
            Capacity = 48,
            Items =
            {
                new AppEntityPayload.Item
                {
                    ItemId = 1, Quantity = 1, ItemIsBlueprint = false
                }
            }
        });

        Assert.NotNull(capture.Storage);
        Assert.Null(capture.Smart);
        Assert.NotNull(capture.Raw);
    }

    private sealed record RoutingCapture
    {
        public RustPlusApi.Data.Events.EntityChangedEventArg? Raw { get; set; }
        public RustPlusApi.Data.Events.SmartDeviceEventArg? Smart { get; set; }
        public RustPlusApi.Data.Events.StorageMonitorEventArg? Storage { get; set; }
    }

    /// <summary>Exposes the protected members of <see cref="RustPlus"/> for direct unit testing.</summary>
    private sealed class TestRustPlus() : RustPlus(new DirectConnection("127.0.0.1", 1, 1, 1))
    {
        public void Feed(AppBroadcast? b) => ParseNotification(b);

        /// <summary>Delegates to the inherited protected static IsError.</summary>
        /// <param name="m">The message to check.</param>
        public static bool CallIsError(AppMessage m) => IsError(m);

        /// <summary>Delegates to the inherited protected static GetErrorMessage.</summary>
        /// <param name="m">The message to extract the error from.</param>
        public static string CallGetErrorMessage(AppMessage m) => GetErrorMessage(m);
    }
}
