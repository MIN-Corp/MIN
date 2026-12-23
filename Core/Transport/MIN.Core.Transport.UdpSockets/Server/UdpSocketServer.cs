using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using MIN.Core.Transport.Contracts.Enum;
using MIN.Core.Transport.Contracts.Helpers;
using MIN.Core.Transport.UdpSockets.Helpers;
using MIN.Core.Transport.UdpSockets.Models;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Helpers.Contracts.Models.Enums;
using Open.Nat;

namespace MIN.Core.Transport.UdpSockets.Server;

/// <summary>
/// Сервер Udp Socket для комнаты.
/// Один сокет, логические соединения по id из датаграмм
/// </summary>
internal sealed class UdpSocketServer : IAsyncDisposable
{
    private readonly ILoggerProvider logger;
    private readonly UdpClient listener;
    private readonly ConcurrentDictionary<Guid, UdpSocketConnection> connections = new();

    private CancellationTokenSource? cts;
    private Task? receiveLoop;

    private const int MaximumConnections = 512;
    private readonly static TimeSpan idleConnectionTimeout = TimeSpan.FromMinutes(5);
    private readonly static TimeSpan idleSweepInterval = TimeSpan.FromMinutes(1);

    private Timer? idleSweepTimer;

    /// <summary>
    /// Порт подключения
    /// </summary>
    public ushort Port { get; }

    /// <summary>
    /// Текущие соединения
    /// </summary>
    public IReadOnlyDictionary<Guid, UdpSocketConnection> Connections => connections;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="UdpSocketServer"/>
    /// </summary>
    public UdpSocketServer(ILoggerProvider logger, int port)
    {
        this.logger = logger;
        listener = new UdpClient(new IPEndPoint(IPAddress.Any, port));
        Port = (ushort)((IPEndPoint)listener.Client.LocalEndPoint!).Port;
    }

    /// <summary>
    /// Событие получения сообщения от соединения
    /// </summary>
    public event Action<UdpSocketServer, (UdpSocketConnection Connection, byte[] Message)>? OnMessageReceived;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        receiveLoop = Task.Run(ReceiveLoopAsync, cts.Token);
        idleSweepTimer = new Timer(_ => EvictIdleConnections(), null, idleSweepInterval, idleConnectionTimeout);
        logger.Log($"Стартанул udp сервер на порту: {Port}");
        return Task.CompletedTask;
    }

    private async Task ReceiveLoopAsync()
    {
        try
        {
            while (!cts!.Token.IsCancellationRequested)
            {
                var result = await listener.ReceiveAsync(cts.Token);
                Guid connectionId;
                byte[] payload;
                UdpSocketConnection connection;

                try
                {
                    (connectionId, payload) = UdpMessage.Parse(result.Buffer);

                    if (!connections.ContainsKey(connectionId))
                    {
                        EvictOverCapConnections();
                    }

                    connection = connections.GetOrAdd(connectionId, _ =>
                    {
                        var conn = new UdpSocketConnection(connectionId, result.RemoteEndPoint, listener);
                        logger.Log($"Клиент подключился (udp): {result.RemoteEndPoint}");
                        return conn;
                    });

                    // На NAT адрес источника — единственный, куда реально можно слать
                    connection.UpdateRemoteEndPoint(result.RemoteEndPoint);
                }
                catch (Exception ex)
                {
                    logger.Log($"Пропускаю некорректную udp датаграмму от {result.RemoteEndPoint}: {ex.Message}", LogLevel.Warning);
                    continue;
                }

                if (payload.Length <= 0)
                {
                    continue;
                }

                {
                    try
                    {
                        OnMessageReceived?.Invoke(this, (connection, payload));
                    }
                    catch (Exception ex)
                    {
                        logger.Log($"Ошибка в обработчике полученного udp-сообщения от {result.RemoteEndPoint}: {ex.Message}", LogLevel.Error);
                    }
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            logger.Log($"Произошла ошибка во время приёма udp: {ex.Message}");
        }
    }

    /// <summary>
    /// Выселить соединения, от которых давно не было датаграмм
    /// </summary>
    private void EvictIdleConnections()
    {
        var lastSeenUtcByConnectionId = connections.ToDictionary(x => x.Key, x => x.Value.LastSeenUtc);

        foreach (var connectionId in UdpConnectionEviction.SelectStale(lastSeenUtcByConnectionId, DateTime.UtcNow, idleConnectionTimeout))
        {
            logger.Log($"Выселяю неактивное udp соединение {connectionId}");
            _ = DisconnectConnectionAsync(connectionId, DisconnectReason.Timeout);
        }
    }

    /// <summary>
    /// Выселить наименее активные соединения при переполнении лимита
    /// </summary>
    private void EvictOverCapConnections()
    {
        var lastSeenUtcByConnectionId = connections.ToDictionary(x => x.Key, x => x.Value.LastSeenUtc);

        foreach (var connectionId in UdpConnectionEviction.SelectLeastActive(lastSeenUtcByConnectionId, MaximumConnections))
        {
            logger.Log("Достигнут лимит udp соединений — выселяю наименее активные", LogLevel.Warning);
            _ = DisconnectConnectionAsync(connectionId, DisconnectReason.Timeout);
        }
    }

    /// <summary>
    /// Разорвать логическое соединение (физически отключить удалённый UdpClient нельзя)
    /// </summary>
    public async Task DisconnectConnectionAsync(Guid connectionId, DisconnectReason reason)
    {
        if (connections.TryRemove(connectionId, out var connection))
        {
            await connection.StopAsync(reason);
        }
    }

    public async ValueTask DisposeAsync()
    {
        cts?.Cancel();

        await PortForwardingHelper.UnmapPortAsync(Port, Protocol.Udp);

        if (receiveLoop != null)
        {
            try
            {
                await receiveLoop.WaitAsync(TimeSpan.FromSeconds(5));
            }
            catch (OperationCanceledException)
            {
                // Receive-loop мог не запуститься вовсе: токен был отменён до старта Task.Run
            }
        }

        listener.Dispose();
        connections.Clear();
        cts?.Dispose();
        idleSweepTimer?.Dispose();
    }
}
