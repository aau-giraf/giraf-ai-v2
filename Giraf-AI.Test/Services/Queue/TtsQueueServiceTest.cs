
using Giraf_AI.DTOs;
using Giraf_AI.Jobs;
using Giraf_AI.Models;
using Giraf_AI.Services.Queue;

namespace Giraf_AI.Test.Services.Queue;

public class TtsQueueServiceTest
{
    private static TtsJob CreateTtsJob()
    {
        var ttsId = Guid.NewGuid().ToString();

        return new TtsJob
        {
            TtsId = ttsId,
            Request = new TtsRequest
            {
                Text = "Hej verden",
                TtsID = ttsId,
                OriginApp = OriginApp.fp,
                Lang = "da"
            }
        };
    }

    [Fact]
    public async Task QueueService_AddToQueueAndRemoveFromQueue_ReturnsSameObject()
    {
        var service = new TtsQueueService();
        var ttsJob = CreateTtsJob();

        await service.AddToQueue(ttsJob, CancellationToken.None);

        var result = await service.RemoveFromQueue(
            CancellationToken.None);

        Assert.Same(ttsJob, result);
    }

    [Fact]
    public async Task QueueService_RemoveFromQueue_ReturnsItemsInOrder()
    {
        // Arrange
        var service = new TtsQueueService();
        var firstTtsJob = CreateTtsJob();
        var secondTtsJob = CreateTtsJob();

        await service.AddToQueue(firstTtsJob, CancellationToken.None);
        await service.AddToQueue(secondTtsJob, CancellationToken.None);

        // Act
        var firstTtsJobResult = await service.RemoveFromQueue(
            CancellationToken.None);

        var secondTtsJobResult = await service.RemoveFromQueue(
            CancellationToken.None);

        // Assert
        Assert.Same(firstTtsJob, firstTtsJobResult);
        Assert.Same(secondTtsJob, secondTtsJobResult);
    }

    [Fact]
    public async Task QueueService_AddToQueue_ThrowsWhenCancelled()
    {
        // Arrange
        var service = new TtsQueueService();
        var ttsJob = CreateTtsJob();

        using var cts = new CancellationTokenSource();

        cts.Cancel();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.AddToQueue(ttsJob, cts.Token).AsTask());
    }

    [Fact]
    public async Task QueueService_RemoveFromQueue_ThrowsWhenCancelled()
    {
        // Arrange
        var service = new TtsQueueService();

        using var cts = new CancellationTokenSource();

        cts.Cancel();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.RemoveFromQueue(cts.Token).AsTask());
    }

    [Fact]
    public async Task QueueService_RemoveFromEmptyQueue_WaitsForItem()
    {
        // Arrange
        var service = new TtsQueueService();
        var ttsJob = CreateTtsJob();

        using var cts = new CancellationTokenSource(
            TimeSpan.FromSeconds(5));

        // Act
        var removeTask = service.RemoveFromQueue(cts.Token).AsTask();

        Assert.False(removeTask.IsCompleted);

        await service.AddToQueue(ttsJob, cts.Token);

        var result = await removeTask;

        // Assert
        Assert.Same(ttsJob, result);
    }

    [Fact]
    public async Task QueueService_AddToFullQueue_WaitsForSpace()
    {
        // Arrange
        var service = new TtsQueueService();

        using var cts = new CancellationTokenSource(
            TimeSpan.FromSeconds(5));

        for (int i = 0; i < 1000; i++)
        {
            await service.AddToQueue(CreateTtsJob(), cts.Token);
        }

        var extraJob = CreateTtsJob();

        // Act
        var addTask = service.AddToQueue(extraJob, cts.Token).AsTask();

        Assert.False(addTask.IsCompleted);

        await service.RemoveFromQueue(cts.Token);

        await addTask;

        // Assert
        Assert.True(addTask.IsCompletedSuccessfully);

        for (int i = 0; i < 999; i++)
        {
            await service.RemoveFromQueue(cts.Token);
        }

        var result = await service.RemoveFromQueue(cts.Token);

        Assert.Same(extraJob, result);
    }

    [Fact]
    public async Task QueueService_AddToFullQueue_ThrowsWhenCancelled()
    {
        // Arrange
        var service = new TtsQueueService();

        using var cts = new CancellationTokenSource(
            TimeSpan.FromSeconds(5));

        for (int i = 0; i < 1000; i++)
        {
            await service.AddToQueue(CreateTtsJob(), cts.Token);
        }

        var extraJob = CreateTtsJob();

        // Act
        var addTask = service.AddToQueue(extraJob, cts.Token).AsTask();

        Assert.False(addTask.IsCompleted);

        cts.Cancel();

        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => addTask);
    }
}
