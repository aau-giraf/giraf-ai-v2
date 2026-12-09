using System.Threading.Channels;
using Giraf_AI.Jobs;
using Giraf_AI.Services.Queue;

namespace Giraf_AI.Test.Services.Queue;

public class TtsQueueServiceMock : IQueueService<TtsJob>
{
    private readonly Channel<TtsJob> _queue =
        Channel.CreateUnbounded<TtsJob>();

    private readonly Channel<TtsJob> _addedJobs =
        Channel.CreateUnbounded<TtsJob>();

    public async ValueTask AddToQueue(
        TtsJob job, CancellationToken cancellationToken)
    {
        await _addedJobs.Writer.WriteAsync(job, cancellationToken);
        await _queue.Writer.WriteAsync(job, cancellationToken);
    }

    public ValueTask<TtsJob> RemoveFromQueue(
        CancellationToken cancellationToken) =>
        _queue.Reader.ReadAsync(cancellationToken);

    public ValueTask<TtsJob> WaitForAddedJobAsync(
        CancellationToken cancellationToken) =>
        _addedJobs.Reader.ReadAsync(cancellationToken);
}