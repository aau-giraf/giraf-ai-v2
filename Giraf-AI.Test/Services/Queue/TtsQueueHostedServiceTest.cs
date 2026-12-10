
using System.Net;
using Giraf_AI.Data;
using Giraf_AI.Models;
using Giraf_AI.Services;
using Giraf_AI.Services.Queue;
using Giraf_AI.Test.TestHelpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Giraf_AI.Test.Services.Queue;

public class TtsQueueHostedServiceTest : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres =
        new PostgreSqlBuilder("postgres:17").Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        await using var db = CreateDbContext();
        await db.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
    }

    private void ConfigureDb(DbContextOptionsBuilder options)
    {
        options.UseNpgsql(
            _postgres.GetConnectionString(),
            npgsqlOptions =>
            {
                npgsqlOptions.MapEnum<IdType>("id_type", "public");
                npgsqlOptions.MapEnum<LangType>("language", "public");
                npgsqlOptions.MapEnum<OriginApp>("origin_app", "public");
            });
    }

    private AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>();

        ConfigureDb(options);

        return new AppDbContext(options.Options);
    }

    public static TtsQueue CreateTtsQueue()
    {
        return new TtsQueue
        {
            Prompt = "Hej verden",
            TtsId = "1234",
            Lang = LangType.da,
            OriginApp = OriginApp.fp,
            Received = DateTime.UtcNow
        };
    }

    private static TtsService CreateTtsService(
        HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        var daService = ServiceFactory.CreateTtsGenServiceDa(
            new HttpResponseMessage(statusCode)
            {
                Content = new ByteArrayContent([1, 2, 3, 4])
            });

        var enService = ServiceFactory.CreateTtsGenServiceEn(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent([1, 2, 3, 4])
            });

        return ServiceFactory.CreateTtsService(daService, enService);
    }

    [Theory]
    [InlineData(LangType.da, OriginApp.fp, "da")]
    [InlineData(LangType.da, OriginApp.vta, "da")]
    [InlineData(LangType.en, OriginApp.fp, "en")]
    [InlineData(LangType.en, OriginApp.vta, "en")]
    public async Task ProcessesRestoredJobAndDeletesQueueEntry(
        LangType language,
        OriginApp originApp,
        string expectedLanguage)
    {
        var queueEntry = CreateTtsQueue();
        queueEntry.Lang = language;
        queueEntry.OriginApp = originApp;

        await using (var db = CreateDbContext())
        {
            db.TtsQueues.Add(queueEntry);
            await db.SaveChangesAsync();
        }

        var queue = new TtsQueueServiceMock();
        var ttsService = CreateTtsService();

        using var response = new HttpResponseMessage(
            HttpStatusCode.Accepted);

        var (provider, handler) =
            ServiceFactory.CreateTtsQueueHostedService(
                queue, ttsService, ConfigureDb, response);

        using (provider)
        {
            var hostedService =
                provider.GetRequiredService<TtsQueueHostedService>();

            await hostedService.StartAsync(CancellationToken.None);

            try
            {
                var restoredJob = await queue
                    .WaitForAddedJobAsync(CancellationToken.None)
                    .AsTask()
                    .WaitAsync(TimeSpan.FromSeconds(5));

                var result = await restoredJob.Completion.Task
                    .WaitAsync(TimeSpan.FromSeconds(5));

                Assert.Equal(queueEntry.TtsId, restoredJob.TtsId);
                Assert.Equal(queueEntry.Prompt, restoredJob.Request.Text);
                Assert.Equal(queueEntry.OriginApp,
                    restoredJob.Request.OriginApp);
                Assert.Equal(expectedLanguage, restoredJob.Request.Lang);

                Assert.Equal(queueEntry.TtsId, result.TtsId);
                Assert.Equal(queueEntry.Prompt, result.Text);
                Assert.NotEmpty(result.Audio);

                Assert.Equal(1, handler.RequestCount);

                await using var verifyDb = CreateDbContext();

                Assert.Empty(await verifyDb.TtsQueues.ToListAsync());
            }
            finally
            {
                await hostedService.StopAsync(CancellationToken.None);
            }
        }
    }

    [Fact]
    public async Task DeliverResultUntilAccepted_RetriesIfNotAccepted()
    {
        var queueEntry = CreateTtsQueue();

        await using (var db = CreateDbContext())
        {
            db.TtsQueues.Add(queueEntry);
            await db.SaveChangesAsync();
        }

        var queue = new TtsQueueServiceMock();
        var ttsService = CreateTtsService();

        using var rejectedResponse = new HttpResponseMessage(
            HttpStatusCode.BadRequest);

        using var acceptedResponse = new HttpResponseMessage(
            HttpStatusCode.Accepted);

        var (provider, handler) =
            ServiceFactory.CreateTtsQueueHostedService(
                queue, ttsService, ConfigureDb,
                rejectedResponse, acceptedResponse);

        using (provider)
        {
            var hostedService =
                provider.GetRequiredService<TtsQueueHostedService>();

            await hostedService.StartAsync(CancellationToken.None);

            try
            {
                var restoredJob = await queue
                    .WaitForAddedJobAsync(CancellationToken.None)
                    .AsTask()
                    .WaitAsync(TimeSpan.FromSeconds(5));

                await restoredJob.Completion.Task
                    .WaitAsync(TimeSpan.FromSeconds(5));

                Assert.Equal(2, handler.RequestCount);

                await using var verifyDb = CreateDbContext();

                Assert.Empty(await verifyDb.TtsQueues.ToListAsync());
            }
            finally
            {
                await hostedService.StopAsync(CancellationToken.None);
            }
        }
    }

    [Fact]
    public async Task DeliverResultUntilAccepted_ContinuesRetryingIfNeverAccepted()
    {
        var queueEntry = CreateTtsQueue();

        await using (var db = CreateDbContext())
        {
            db.TtsQueues.Add(queueEntry);
            await db.SaveChangesAsync();
        }

        var queue = new TtsQueueServiceMock();
        var ttsService = CreateTtsService();

        var (provider, handler) =
            ServiceFactory.CreateTtsQueueHostedService(
                queue, ttsService, ConfigureDb,
                () => new HttpResponseMessage(HttpStatusCode.BadRequest));

        using (provider)
        {
            var hostedService =
                provider.GetRequiredService<TtsQueueHostedService>();

            await hostedService.StartAsync(CancellationToken.None);

            try
            {
                var restoredJob = await queue
                    .WaitForAddedJobAsync(CancellationToken.None)
                    .AsTask()
                    .WaitAsync(TimeSpan.FromSeconds(5));

                using var timeout = new CancellationTokenSource(
                    TimeSpan.FromSeconds(10));

                const int expectedAttempts = 5;

                while (handler.RequestCount < expectedAttempts)
                {
                    await Task.Delay(10, timeout.Token);
                }

                Assert.True(handler.RequestCount >= expectedAttempts);

                Assert.False(restoredJob.Completion.Task.IsCompleted);

                await using var verifyDb = CreateDbContext();

                Assert.True(await verifyDb.TtsQueues.AnyAsync(
                    entry => entry.TtsId == queueEntry.TtsId));
            }
            finally
            {
                await hostedService.StopAsync(CancellationToken.None);
            }
        }
    }

    [Fact]
    public async Task ProcessJob_GenerationFails_KeepsQueueEntry()
    {
        var queueEntry = CreateTtsQueue();

        await using (var db = CreateDbContext())
        {
            db.TtsQueues.Add(queueEntry);
            await db.SaveChangesAsync();
        }

        var queue = new TtsQueueServiceMock();

        var ttsService = CreateTtsService(
            HttpStatusCode.InternalServerError);

        using var response = new HttpResponseMessage(
            HttpStatusCode.Accepted);

        var (provider, handler) =
            ServiceFactory.CreateTtsQueueHostedService(
                queue, ttsService, ConfigureDb, response);

        using (provider)
        {
            var hostedService =
                provider.GetRequiredService<TtsQueueHostedService>();

            await hostedService.StartAsync(CancellationToken.None);

            try
            {
                var restoredJob = await queue
                    .WaitForAddedJobAsync(CancellationToken.None)
                    .AsTask()
                    .WaitAsync(TimeSpan.FromSeconds(5));

                var exception = await Record.ExceptionAsync(() =>
                    restoredJob.Completion.Task
                        .WaitAsync(TimeSpan.FromSeconds(5)));

                Assert.IsType<HttpRequestException>(exception);

                Assert.Equal(0, handler.RequestCount);

                await using var verifyDb = CreateDbContext();

                Assert.True(await verifyDb.TtsQueues.AnyAsync(
                    entry => entry.TtsId == queueEntry.TtsId));
            }
            finally
            {
                await hostedService.StopAsync(CancellationToken.None);
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeliverResultUntilAccepted_RetriesAfterCommunicationFailure(
        bool timeout)
    {
        var queueEntry = CreateTtsQueue();

        await using (var db = CreateDbContext())
        {
            db.TtsQueues.Add(queueEntry);
            await db.SaveChangesAsync();
        }

        var queue = new TtsQueueServiceMock();
        var ttsService = CreateTtsService();

        int attempts = 0;

        var (provider, handler) =
            ServiceFactory.CreateTtsQueueHostedService(
                queue,
                ttsService,
                ConfigureDb,
                () =>
                {
                    attempts++;

                    if (attempts == 1)
                    {
                        if (timeout)
                            throw new TaskCanceledException("Request timed out");

                        throw new HttpRequestException("Connection failed");
                    }

                    return new HttpResponseMessage(
                        HttpStatusCode.Accepted);
                });

        using (provider)
        {
            var hostedService =
                provider.GetRequiredService<TtsQueueHostedService>();

            await hostedService.StartAsync(CancellationToken.None);

            try
            {
                var restoredJob = await queue
                    .WaitForAddedJobAsync(CancellationToken.None)
                    .AsTask()
                    .WaitAsync(TimeSpan.FromSeconds(5));

                var result = await restoredJob.Completion.Task
                    .WaitAsync(TimeSpan.FromSeconds(5));

                Assert.Equal(2, handler.RequestCount);
                Assert.Equal(queueEntry.TtsId, result.TtsId);
                Assert.NotEmpty(result.Audio);

                await using var db = CreateDbContext();

                Assert.Empty(db.TtsQueues);
            }
            finally
            {
                await hostedService.StopAsync(CancellationToken.None);
            }
        }
    }
}
