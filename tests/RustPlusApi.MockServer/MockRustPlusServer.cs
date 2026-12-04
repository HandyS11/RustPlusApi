using ProtoBuf;
using RustPlusContracts;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;

namespace RustPlusApi.MockServer;

/// <summary>
/// A minimal in-process Rust+ server that speaks the real wire protocol over a WebSocket.
/// It accepts an <see cref="AppRequest"/>, runs it through a responder, and replies with an
/// <see cref="AppMessage"/> serialized with the same contract types the library uses, so
/// request/response stay in lockstep with the schema. It can also push broadcasts on demand.
/// </summary>
public sealed class MockRustPlusServer : IAsyncDisposable
{
    /// <summary>How long a broadcast waits for a client that is still connecting.</summary>
    private static readonly TimeSpan ClientWait = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Completes when the first client's socket is registered. The client's <c>ConnectAsync</c> returns
    /// as soon as its side of the handshake is done, which can be just before this server's accept loop
    /// hands the socket over, so a broadcast sent straight after connecting waits for this instead of
    /// failing.
    /// </summary>
    private readonly TaskCompletionSource<bool> _clientConnected =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly CancellationTokenSource _cts = new();
    private readonly HttpListener _listener = new();
    private readonly Func<AppRequest, AppMessage?> _responder;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private Task? _acceptLoop;

    private WebSocket? _activeSocket;

    private MockHandshake? _lastHandshake;

    /// <summary>
    /// Creates a server on a free loopback port.
    /// </summary>
    /// <param name="responder">
    /// Maps a request to its response. Returning <see langword="null"/> sends nothing.
    /// Defaults to <see cref="MockResponses.Default"/>.
    /// </param>
    public MockRustPlusServer(Func<AppRequest, AppMessage?>? responder = null)
    {
        _responder = responder ?? MockResponses.Default;
        Port = GetFreePort();
        _listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
    }

    /// <summary>The loopback port the server listens on.</summary>
    public int Port { get; }

    /// <summary>The host the client should connect to (always loopback).</summary>
    public static string Host => "127.0.0.1";

    /// <summary>The most recent WebSocket upgrade request the server accepted, or <see langword="null"/>
    /// before the first. Recorded before the handshake completes, so it is visible as soon as the
    /// client's <c>ConnectAsync</c> returns.</summary>
    public MockHandshake? LastHandshake => Volatile.Read(ref _lastHandshake);

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync();

        // Abort rather than attempt a graceful close handshake. The client may already be gone
        // (e.g. disposed without sending a close frame), in which case CloseAsync would block
        // forever waiting for an acknowledgement that never arrives.
        _activeSocket?.Abort();

        if (_listener.IsListening)
        {
            _listener.Stop();
        }

        _listener.Close();

        if (_acceptLoop is not null)
        {
            try
            {
                await _acceptLoop;
            }
            catch (OperationCanceledException)
            {
                /* expected on shutdown */
            }
        }

        _cts.Dispose();
        _sendLock.Dispose();
        _activeSocket?.Dispose();
    }

    /// <summary>Starts listening and accepting connections.</summary>
    public void Start()
    {
        _listener.Start();
        _acceptLoop = Task.Run(() => AcceptLoopAsync(_cts.Token), _cts.Token);
    }

    /// <summary>
    /// Pushes a broadcast to the connected client, first waiting (up to <see cref="ClientWait"/>) for a
    /// client that has connected but is not registered yet.
    /// </summary>
    /// <param name="broadcast">The broadcast payload to push.</param>
    /// <exception cref="InvalidOperationException">Thrown when no client connects in time.</exception>
    public async Task BroadcastAsync(AppBroadcast broadcast)
    {
        var socket = await ConnectedSocketAsync();
        await SendAsync(socket, MockResponses.Broadcast(broadcast), _cts.Token);
    }

    /// <summary>Pushes raw bytes to the connected client as one binary message, bypassing protobuf
    /// serialization, so a test can send a payload larger than any real message. Waits like
    /// <see cref="BroadcastAsync"/> for a client that is not registered yet.</summary>
    /// <param name="payload">The exact bytes to send as a single binary WebSocket message.</param>
    /// <exception cref="InvalidOperationException">Thrown when no client connects in time.</exception>
    public async Task BroadcastRawAsync(byte[] payload)
    {
        var socket = await ConnectedSocketAsync();
        await _sendLock.WaitAsync(_cts.Token);
        try
        {
            await socket.SendAsync(
                new ArraySegment<byte>(payload),
                WebSocketMessageType.Binary,
                endOfMessage: true,
                _cts.Token);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    /// <summary>The registered client socket, waiting up to <see cref="ClientWait"/> for the first one.</summary>
    /// <exception cref="InvalidOperationException">Thrown when no client connects in time.</exception>
    private async Task<WebSocket> ConnectedSocketAsync()
    {
        if (_activeSocket is { } socket)
        {
            return socket;
        }

        try
        {
            await _clientConnected.Task.WaitAsync(ClientWait, _cts.Token);
        }
        catch (TimeoutException ex)
        {
            throw new InvalidOperationException("No client is connected to the mock server.", ex);
        }

        return _activeSocket!;
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception) when (ct.IsCancellationRequested)
            {
                break;
            }

            try
            {
                if (!context.Request.IsWebSocketRequest)
                {
                    context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
                    context.Response.Close();
                    continue;
                }

                var offered = (context.Request.Headers["Sec-WebSocket-Protocol"] ?? string.Empty)
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                Volatile.Write(ref _lastHandshake, new MockHandshake(context.Request.Url!.AbsolutePath, offered));

                // Echo the first offered subprotocol, as a server must for a client that offers any
                // (browsers fail the handshake otherwise); none offered, none selected.
                var wsContext = await context.AcceptWebSocketAsync(offered.Length > 0 ? offered[0] : null);
                _ = Task.Run(() => HandleClientAsync(wsContext.WebSocket, ct), ct);
            }
            catch (Exception) when (ct.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task HandleClientAsync(WebSocket socket, CancellationToken ct)
    {
        _activeSocket = socket;
        _clientConnected.TrySetResult(true);
        var buffer = new byte[8192];

        while (socket.State == WebSocketState.Open && !ct.IsCancellationRequested)
        {
            await using var message = new MemoryStream();
            WebSocketReceiveResult result;
            try
            {
                do
                {
                    result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, string.Empty, ct);
                        return;
                    }

                    await message.WriteAsync(buffer.AsMemory(0, result.Count), ct);
                } while (!result.EndOfMessage);
            }
            catch (Exception) when (ct.IsCancellationRequested || socket.State != WebSocketState.Open)
            {
                return;
            }

            message.Position = 0;
            var request = Serializer.Deserialize<AppRequest>(message);
            var response = _responder(request);
            if (response is null)
            {
                continue;
            }

            await SendAsync(socket, response, ct);
        }
    }

    private async Task SendAsync(WebSocket socket, AppMessage message, CancellationToken ct)
    {
        await using var buffer = new MemoryStream();
        Serializer.Serialize(buffer, message);
        var bytes = buffer.ToArray();
        await _sendLock.WaitAsync(ct);
        try
        {
            await socket.SendAsync(
                new ArraySegment<byte>(bytes),
                WebSocketMessageType.Binary,
                endOfMessage: true,
                ct);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
