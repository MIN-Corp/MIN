using System.Collections.Concurrent;
using MIN.Core.Messaging.Contracts.Enums;
using MIN.Core.Transport.Contracts.Enum;
using MIN.Core.Transport.Contracts.Events;
using MIN.Core.Transport.Contracts.Helpers;
using MIN.Core.Transport.Contracts.Interfaces;
using MIN.Core.Transport.Contracts.Models;
using MIN.Core.Transport.TcpSockets.Client;
using MIN.Core.Transport.TcpSockets.Models;
using MIN.Core.Transport.TcpSockets.Server;
using MIN.Helpers.Contracts.Interfaces;
using MIN.Helpers.Contracts.Models.Enums;
using Open.Nat;

namespace MIN.Core.Transport.TcpSockets;

/// <summary>
/// Реализация передачи данных на основе Tcp Socket
/// </summary>
public class TcpTransport : ITransport, IAsyncDisposable
{
    private readonly ILoggerProvider logger;
    private readonly ConcurrentDictionary<Guid, TcpSocketServer> servers = new();
    private readonly ConcurrentDictionary<Guid, TcpSocketClient> clients = new();
    private readonly ConcurrentDictionary<Guid, IReadOnlyList<IEndpoint>> cachedServerEndpoints = new();

    /// <inheritdoc />
    public event EventHandler<RawMessageReceivedEventArgs>? RawMessageReceived;

    /// <inheritdoc />
    public event EventHandler<ConnectionStateChangedEventArgs>? ConnectionStateChanged;

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="TcpTransport"/>
    /// </summary>
    public TcpTransport(ILoggerProvider logger)
    {
        this.logger = logger;
    }

    /// <inheritdoc />
    public async Task<Guid> StartHostingAsync(Guid? serverConnectionId, ushort? preferredPort, int? sequentialAttempts, CancellationToken cancellationToken)
    {
        var connectionId = serverConnectionId ?? Guid.NewGuid();

        var port = PortProvider.AllocatePort(TransportType.Tcp, preferredPort, sequentialAttempts);
        var server = new TcpSocketServer(logger, port);

        server.OnMessageReceived += (TcpSocketServer _, (TcpSocketConnection conn, byte[] msg) eventArgs) =>
        {
            var args = new RawMessageReceivedEventArgs(eventArgs.msg, eventArgs.conn.Id, connectionId);
            RawMessageReceived?.Invoke(this, args);
        };

        server.OnConnectionEstablished += (_, conn) =>
        {
            var args = new ConnectionStateChangedEventArgs(conn.Id, true, serverConnectionId: connectionId)
            {
                RemoteEndPoint = conn.RemoteEndPoint,
            };
            ConnectionStateChanged?.Invoke(this, args);
        };

        server.ConnectionDisconnected += (TcpSocketServer _, (TcpSocketConnection conn, DisconnectReason reason) eventArgs) =>
        {
            var args = new ConnectionStateChangedEventArgs(eventArgs.conn.Id, false, eventArgs.reason, connectionId);
            ConnectionStateChanged?.Invoke(this, args);
        };

        try
        {
            await server.StartAsync(cancellationToken);
        }
        catch
        {
            await server.DisposeAsync();
            PortProvider.ReleasePort(port, TransportType.Tcp);
            throw;
        }

        servers.TryAdd(connectionId, server);

        return connectionId;
    }

    /// <inheritdoc />
    public async Task StopHostingAsync(Guid connectionId)
    {
        if (servers.TryRemove(connectionId, out var server))
        {
            await server.DisposeAsync();
            PortProvider.ReleasePort(server.Port, TransportType.Tcp);
        }

        cachedServerEndpoints.TryRemove(connectionId, out _);
    }

    /// <inheritdoc />
    public async Task<Guid> ConnectAsync(IEndpoint endpoint, Guid? connectionId, CancellationToken cancellationToken)
    {
        if (endpoint is not TcpEndpoint tcpEp)
        {
            throw new ArgumentException("Endpoint must be TcpEndpoint");
        }

        var client = new TcpSocketClient(logger);
        client.OnMessageReceived += msg =>
        {
            var args = new RawMessageReceivedEventArgs(msg, client.ConnectionId);
            RawMessageReceived?.Invoke(this, args);
        };
        client.OnDisconnected += reason =>
        {
            clients.TryRemove(client.ConnectionId, out _);
            var args = new ConnectionStateChangedEventArgs(client.ConnectionId, false, reason);
            ConnectionStateChanged?.Invoke(this, args);
        };

        var connectedConnectionId = await client.ConnectAsync(tcpEp.IpAddress, tcpEp.Port, connectionId, cancellationToken);
        clients.TryAdd(connectedConnectionId, client);

        var connectedArgs = new ConnectionStateChangedEventArgs(connectedConnectionId, true);
        ConnectionStateChanged?.Invoke(this, connectedArgs);

        return connectedConnectionId;
    }

    /// <inheritdoc />
    public async Task SendAsync(ReadOnlyMemory<byte> data, Guid receipientConnectionId, Guid? serverConnectionId, MessageChannel channel, CancellationToken cancellationToken)
    {
        if (clients.TryGetValue(receipientConnectionId, out var client))
        {
            await client.SendAsync(data, cancellationToken);
            return;
        }

        if (servers.TryGetValue(serverConnectionId ?? Guid.Empty, out var server) &&
            server.Connections.TryGetValue(receipientConnectionId, out var conn))
        {
            await conn.SendAsync(data, cancellationToken);
            return;
        }

        logger.Log("Попытка отправить сообщение, не подключившись, игнорю", LogLevel.Warning);
    }

    /// <inheritdoc />
    public async Task BroadcastAsync(ReadOnlyMemory<byte> data, Guid connectionId, IEnumerable<Guid>? excludeConnections, MessageChannel channel, CancellationToken cancellationToken)
    {
        var excludeSet = excludeConnections?.ToHashSet() ?? [];

        if (servers.TryGetValue(connectionId, out var server))
        {
            var tasks = server.Connections.Values
                .Where(conn => !excludeSet.Contains(conn.Id))
                .Select(conn => conn.SendAsync(data, cancellationToken));
            await Task.WhenAll(tasks);
        }
    }

    /// <inheritdoc />
    public async Task<IEnumerable<IEndpoint>> SetUpEndpoints(Guid connectionId, NetworkOptions networkOptions, NetworkOptions? oldNetworkOptions, CancellationToken cancellationToken)
    {
        if (!servers.TryGetValue(connectionId, out var server))
        {
            throw new InvalidOperationException($"Connection {connectionId} is not hosted locally");
        }

        var includeWan = networkOptions.EnablePortForwarding;

        if ((oldNetworkOptions == null && networkOptions.EnablePortForwarding)
            || (oldNetworkOptions.HasValue && networkOptions.EnablePortForwarding && !oldNetworkOptions.Value.EnablePortForwarding))
        {
            ResultCodes? result = ResultCodes.UnknownError;
            try
            {
                result = await PortForwardingHelper.MapPortAsync(server.Port, Protocol.Tcp, cancellationToken, $"Room {server.Port}");
            }
            catch
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            switch (result)
            {
                case ResultCodes.Success:
                    logger.Log($"Порт проброшен. Публичный порт: {server.Port}");
                    break;

                case ResultCodes.ConflictInMappingEntry:
                    const string conflictMessage = "UPnP конфликтует с текущим портом. Клиенты из Интернета не могут подключиться, если порт не проброшен вручную. Попробуйте повторить попытку";
                    logger.Log(conflictMessage, LogLevel.Error);
                    throw new InvalidOperationException(conflictMessage);

                case ResultCodes.UnknownError:
                    const string message = "UPnP не доступен. Клиенты из Интернета не могут подключиться, если порт не проброшен вручную. Либо ну удалось получить публичный адрес.";
                    logger.Log(message, LogLevel.Error);
                    throw new InvalidOperationException(message);
            }
        }
        else if (oldNetworkOptions.HasValue && !networkOptions.EnablePortForwarding && oldNetworkOptions.Value.EnablePortForwarding)
        {
            await PortForwardingHelper.UnmapPortAsync(server.Port, Protocol.Tcp, cancellationToken);
        }

        IEnumerable<MachineKnownIp> knownIps = [];

        try
        {
            knownIps = await NetworkHelper.GetAllKnownIpsAsync(includeWan, networkOptions.EnableRadmin, cancellationToken);
        }
        catch
        {
            if ((oldNetworkOptions == null && networkOptions.EnablePortForwarding)
                || (oldNetworkOptions.HasValue && networkOptions.EnablePortForwarding && !oldNetworkOptions.Value.EnablePortForwarding))
            {
                await PortForwardingHelper.UnmapPortAsync(server.Port, Protocol.Tcp, cancellationToken);
            }
            cancellationToken.ThrowIfCancellationRequested();
        }

        var endpoints = knownIps.Select(ip => new TcpEndpoint
        {
            Origin = ip.Origin,
            IpAddress = ip.Address.ToString(),
            NetworkName = ip.NetworkName,
            Port = server.Port
        }).ToList();

        if (networkOptions.EnablePortForwarding && endpoints.All(ep => ep.Origin != AddressOrigin.Wan))
        {
            logger.Log("Порт проброшен на роутере, но публичный IP-адрес не определён (двойной NAT/CGNAT или сервисы определения IP недоступны). Подключения из интернета будут невозможны", LogLevel.Warning);
        }

        cachedServerEndpoints[connectionId] = endpoints;

        return endpoints;
    }

    /// <inheritdoc />
    public IEnumerable<IEndpoint> GetEndpoints(Guid serverConnectionId)
    {
        if (!servers.ContainsKey(serverConnectionId))
        {
            throw new InvalidOperationException($"Connection {serverConnectionId} is not hosted locally");
        }

        if (!cachedServerEndpoints.TryGetValue(serverConnectionId, out var endpoints))
        {
            throw new InvalidOperationException($"Endpoints for connection {serverConnectionId} are not set up yet");
        }

        return endpoints;
    }

    /// <inheritdoc />
    public async Task DisconnectClientAsync(Guid clientConnectionId, Guid? serverConnectionId, DisconnectReason reason = DisconnectReason.None)
    {
        logger.Log($"Отключаю соединения с id {clientConnectionId}");
        if (servers.TryGetValue(serverConnectionId ?? Guid.Empty, out var server) &&
            server.Connections.TryGetValue(clientConnectionId, out var conn))
        {
            await conn.StopAsync(reason);
        }
        else if (clients.TryGetValue(clientConnectionId, out var client))
        {
            await client.StopAsync(reason);
            clients.TryRemove(clientConnectionId, out _);
        }
        else
        {
            logger.Log($"Не удалось отключить соединение {clientConnectionId}: не найдено ни на сервере, ни среди клиентов", LogLevel.Warning);
        }
    }

    /// <inheritdoc />
    public async Task DisconnectAsync(Guid connectionId, DisconnectReason reason)
    {
        await DisconnectClientAsync(connectionId, null, reason);
    }

    /// <inheritdoc cref="IAsyncDisposable.DisposeAsync"/>
    public async ValueTask DisposeAsync()
    {
        foreach (var server in servers.Values)
        {
            await server.DisposeAsync();
        }
        foreach (var client in clients.Values)
        {
            await client.DisposeAsync();
        }
    }
}
