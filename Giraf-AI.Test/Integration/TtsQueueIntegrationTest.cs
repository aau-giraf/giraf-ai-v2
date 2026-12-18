using System.Net;
using System.Net.Http.Json;
using Giraf_AI.Data;
using Giraf_AI.DTOs;
using Giraf_AI.Jobs;
using Giraf_AI.Models;
using Giraf_AI.Services.Queue;
using Giraf_AI.Test.Services.Queue;
using Giraf_AI.Test.TestHelpers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Giraf_AI.Test.Integration;

public class TtsQueueIntegrationTest(ApiFactory factory)
    : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("da", LangType.da, OriginApp.fp)]
    [InlineData("da", LangType.da, OriginApp.vta)]
    [InlineData("en", LangType.en, OriginApp.fp)]
    [InlineData("en", LangType.en, OriginApp.vta)]
    public async Task TtsRequest_IsPersistedAndRestoredCorrectly(
        string language,
        LangType expectedLanguage,
        OriginApp originApp)
    {
        // Arrange
        var request = new TtsRequest
        {
            Text = language == "da" ? "Hej verden" : "Hello world",
            TtsID = Guid.NewGuid().ToString(),
            Lang = language,
            OriginApp = originApp
        };

        // Start first API without the TTS background worker
        // TTS background worker is not called
        // The TtsQueueHostedService runs in the background and automatically takes jobs
        // When test tries to verify the request existing in the queue there is nothing to verify anymore
        using (var firstApi = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                var worker = services.Single(s =>
                    s.ServiceType == typeof(IHostedService) &&
                    s.ImplementationType ==
                        typeof(TtsQueueHostedService));

                services.Remove(worker);
            });
        }))
        {
            using var client = firstApi.CreateClient(
                new WebApplicationFactoryClientOptions
                {
                    BaseAddress = new Uri("https://localhost")
                });

            // Send HTTP request
            var response = await client.PostAsJsonAsync(
                "/api/tts", request);

            Assert.Equal(
                HttpStatusCode.Accepted, response.StatusCode);

            // Verify that the request has entered the database
            using var scope = firstApi.Services.CreateScope();

            var db = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            var entry = await db.TtsQueues.SingleAsync();

            Assert.Equal(request.TtsID, entry.TtsId);
            Assert.Equal(request.Text, entry.Prompt);
            Assert.Equal(expectedLanguage, entry.Lang);
            Assert.Equal(request.OriginApp, entry.OriginApp);

            // Verify that the request entered the actual queue
            var queue = firstApi.Services
                .GetRequiredService<IQueueService<TtsJob>>();

            var job = await queue
                .RemoveFromQueue(CancellationToken.None)
                .AsTask()
                .WaitAsync(TimeSpan.FromSeconds(5));

            Assert.Equal(request.TtsID, job.TtsId);
            Assert.Equal(request.Text, job.Request.Text);
            Assert.Equal(request.Lang, job.Request.Lang);
            Assert.Equal(request.OriginApp, job.Request.OriginApp);
        }

        // First API is now shut down. (After "using" block "firstApi.Dispose()" gets called automatically)
        // The PostgreSQL database is still running.
        // lifetime is managed separately by ApiFactory

        // Create a new empty mock queue to see if the persisted request is restored when the API starts again.
        var restoredQueue = new TtsQueueServiceMock();

        // Start second API with the TTS worker enabled
        using var secondApi = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IQueueService<TtsJob>>();

                //Mock queue is registered as singleton so the background worker and test use the same instance
                services.AddSingleton<IQueueService<TtsJob>>(
                    restoredQueue);

                // Mock external AI providers (not relying on external AI models)
                foreach (var name in new[] { "TtsDa", "TtsEn" })
                {
                    services.AddHttpClient(name)
                        .ConfigurePrimaryHttpMessageHandler(() =>
                            new FakeHttpMessageHandler(() =>
                                new HttpResponseMessage(HttpStatusCode.OK)
                                {
                                    //fake audio is returned to simulate a successful audio generation
                                    Content = new ByteArrayContent(
                                        [1, 2, 3, 4])
                                }));
                }

                // Mock external callback endpoints (endpoints of FP and VTA)
                foreach (var name in new[] { "TtsFp", "TtsVta" })
                {
                    services.AddHttpClient(name)
                        .ConfigurePrimaryHttpMessageHandler(() =>
                            new FakeHttpMessageHandler(() =>
                                new HttpResponseMessage(
                                    HttpStatusCode.Accepted)));
                }
            });
        });

        // Start the second API instance by creating an HTTP client.
        // This also starts the TTS background worker.
        using var restartedClient = secondApi.CreateClient();

        // No new HTTP request is sent to the second API.
        // The original request must be recovered from the database.
        // Wait for the background worker to restore the persisted request and add it to the new queue.
        // There is a timeout so we don't have to wait for ever if something fails
        var restoredJob = await restoredQueue
            .WaitForAddedJobAsync(CancellationToken.None)
            .AsTask()
            .WaitAsync(TimeSpan.FromSeconds(5));

        // Compare restored job with the original request
        Assert.Equal(request.TtsID, restoredJob.TtsId);
        Assert.Equal(request.TtsID, restoredJob.Request.TtsID);
        Assert.Equal(request.Text, restoredJob.Request.Text);
        Assert.Equal(request.Lang, restoredJob.Request.Lang);
        Assert.Equal(
            request.OriginApp, restoredJob.Request.OriginApp);

        // Verify that the restored request was successfully processed
        // and that the result contains the expected ID, text and audio data.
        var result = await restoredJob.Completion.Task
            .WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(request.TtsID, result.TtsId);
        Assert.Equal(request.Text, result.Text);
        Assert.NotEmpty(result.Audio);

        // Verify if the completed request is deleted
        using var finalScope = secondApi.Services.CreateScope();

        var finalDb = finalScope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        Assert.Empty(await finalDb.TtsQueues.ToListAsync());
    }
}