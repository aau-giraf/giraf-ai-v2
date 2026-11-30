// Provides the bounded image queue used to decouple API requests from provider calls.
using System.Threading.Channels;
using Giraf_AI.Jobs;

namespace Giraf_AI.Services.Queue;

/// <summary>
/// Implements the image-generation queue.
/// </summary>

public class ImgQueueService : IQueueService<ImageJob>
{
    // Define a constant for the maximum capacity of the queue and create a bounded channel for image jobs
    private const int Capacity = 1000;
    private readonly Channel<ImageJob> _queue = Channel.CreateBounded<ImageJob>(
        new BoundedChannelOptions(Capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        });
    
    

	// Add item to queue
    public async ValueTask AddToQueue(ImageJob job, CancellationToken cancellationToken)
    {
        await _queue.Writer.WriteAsync(job, cancellationToken);
    }

	// Remove item from queue
    public async ValueTask<ImageJob> RemoveFromQueue(CancellationToken cancellationToken)
    {
        return await _queue.Reader.ReadAsync(cancellationToken);
    }
}