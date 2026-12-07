﻿using System.Collections.Concurrent;
using FluentAssertions;
using MIN.Core.Headers.Contracts.Enums;
using MIN.Core.Headers.Contracts.Interfaces;
using MIN.Core.Headers.Services;
using MIN.Core.Streaming.Contracts.Constants;
using MIN.Core.Streaming.Contracts.Events;
using MIN.Core.Streaming.Contracts.Events.Receiving;
using MIN.Core.Streaming.Contracts.Interfaces;
using MIN.Tests.Common;
using Xunit;

namespace MIN.Core.Streaming.Tests;

/// <summary>
/// Тесты ограничений собираемых потоков
/// </summary>
public class StreamLimitsTests
{
    private readonly TestLoggerProvider logger = new();
    private readonly IHeaderManager headerManager = new HeaderManager();
    private readonly InMemoryTransport transport = new();
    private readonly IChunkBufferAssembler assembler;
    private readonly ConcurrentQueue<MessageAssembledEventArgs> assembled = new();
    private readonly ConcurrentQueue<StreamFailedEventArgs> failed = new();
    private readonly Guid roomId = Guid.NewGuid();
    private readonly Guid connectionId = Guid.NewGuid();

    /// <summary>
    /// Инициализирует новый экземпляр <see cref="StreamLimitsTests"/>
    /// </summary>
    public StreamLimitsTests()
    {
        var instance = new ChunkBufferAssembler(transport, headerManager, logger);
        instance.MessageAssembled += (e, _) => { assembled.Enqueue(e); return Task.CompletedTask; };
        instance.OnStreamFailed += (e, _) => { failed.Enqueue(e); return Task.CompletedTask; };
        assembler = instance;
    }

    /// <summary>
    /// Поток с завышенным числом пакетов игнорируется без аллокации буфера
    /// </summary>
    [Fact]
    public async Task OversizedDeclaredTotalShouldBeIgnored()
    {
        // Arrange
        var streamId = Guid.NewGuid();
        var chunk = BuildChunk(streamId, StreamChunkFlags.Start | StreamChunkFlags.Mid, 0,
            StreamingConstants.MaximumStreamChunks + 1, new byte[16]);

        // Act
        await assembler.ProcessStreamChunk(chunk, roomId, connectionId, null, CancellationToken.None);

        // Assert
        assembled.Should().BeEmpty();
        failed.Should().BeEmpty();
    }

    /// <summary>
    /// Поток с нулевым числом пакетов игнорируется
    /// </summary>
    [Fact]
    public async Task ZeroDeclaredTotalShouldBeIgnored()
    {
        // Arrange
        var chunk = BuildChunk(Guid.NewGuid(), StreamChunkFlags.Start | StreamChunkFlags.Mid, 0, 0, new byte[16]);

        // Act
        await assembler.ProcessStreamChunk(chunk, roomId, connectionId, null, CancellationToken.None);

        // Assert
        assembled.Should().BeEmpty();
        failed.Should().BeEmpty();
    }

    /// <summary>
    /// После отклонённого потока валидные потоки продолжают собираться
    /// </summary>
    [Fact]
    public async Task ValidStreamShouldAssembleAfterRejected()
    {
        // Arrange
        var rejectedChunk = BuildChunk(Guid.NewGuid(), StreamChunkFlags.Start | StreamChunkFlags.Mid, 0,
            StreamingConstants.MaximumStreamChunks + 1, new byte[16]);
        var streamId = Guid.NewGuid();
        var data = new byte[] { 1, 2, 3 };
        var chunk = BuildChunk(streamId, StreamChunkFlags.Start | StreamChunkFlags.Mid | StreamChunkFlags.End, 0, 1, data);

        // Act
        await assembler.ProcessStreamChunk(rejectedChunk, roomId, connectionId, null, CancellationToken.None);
        await assembler.ProcessStreamChunk(chunk, roomId, connectionId, null, CancellationToken.None);

        // Assert
        assembled.Should().HaveCount(1);
        assembled.Single().Data.Should().Equal(data);
        failed.Should().BeEmpty();
    }

    /// <summary>
    /// Собрать байты чанка: заголовок + payload
    /// </summary>
    private byte[] BuildChunk(Guid streamId, StreamChunkFlags flags, int index, int total, byte[] data)
    {
        var header = headerManager.BuildStreamChunkHeader(flags, streamId, index, total);
        return header.Concat(data).ToArray();
    }
}
