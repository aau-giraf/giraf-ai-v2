
using Giraf_AI.DTOs;
using Giraf_AI.Models;
using Giraf_AI.Test.Services.Queue;
using Giraf_AI.Test.TestHelpers;
using Microsoft.AspNetCore.Mvc;

namespace Giraf_AI.Test.Controllers;

public class TtsControllerTest
{
    private static TtsRequest CreateTtsRequest(
        Guid? ttsId = null,
        string? language = "da",
        OriginApp? originApp = OriginApp.fp)
    {
        return new TtsRequest
        {
            Text = "Hej verden",
            TtsID = (ttsId ?? Guid.NewGuid()).ToString(),
            Lang = language,
            OriginApp = originApp
        };
    }

    [Theory]
    [InlineData("da", LangType.da, OriginApp.fp)]
    [InlineData("en", LangType.en, OriginApp.fp)]
    [InlineData("da", LangType.da, OriginApp.vta)]
    [InlineData("en", LangType.en, OriginApp.vta)]
    public async Task GetTtsRequest_ProcessesValidRequest(
        string language,
        LangType expectedLanguage,
        OriginApp originApp)
    {
        var ttsRequest = CreateTtsRequest(
            language: language, originApp: originApp);

        var queue = new TtsQueueServiceMock();
        var dbFactory = new DbContextFactory();

        var (controller, dbContext) =
            ServiceFactory.CreateTtsController(
                queue, dbFactory.Configure);

        using var db = dbContext;

        var response = await controller.GenerateTts(
            ttsRequest, CancellationToken.None);

        Assert.IsType<AcceptedResult>(response);

        var job = await queue
            .WaitForAddedJobAsync(CancellationToken.None)
            .AsTask()
            .WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(ttsRequest.TtsID, job.TtsId);
        Assert.Equal(ttsRequest.TtsID, job.Request.TtsID);
        Assert.Equal(ttsRequest.Text, job.Request.Text);
        Assert.Equal(originApp, job.Request.OriginApp);
        Assert.Equal(language, job.Request.Lang);

        var savedEntry = Assert.Single(dbContext.TtsQueues);

        Assert.Equal(ttsRequest.TtsID, savedEntry.TtsId);
        Assert.Equal(ttsRequest.Text, savedEntry.Prompt);
        Assert.Equal(expectedLanguage, savedEntry.Lang);
        Assert.Equal(originApp, savedEntry.OriginApp);

        Assert.False(job.Completion.Task.IsCompleted);
    }

    [Theory]
    [InlineData("DA", "da", LangType.da)]
    [InlineData("Da", "da", LangType.da)]
    [InlineData(" da ", "da", LangType.da)]
    [InlineData("EN", "en", LangType.en)]
    [InlineData("En", "en", LangType.en)]
    [InlineData(" en ", "en", LangType.en)]
    [InlineData(null, "da", LangType.da)]
    [InlineData("", "da", LangType.da)]
    [InlineData(" ", "da", LangType.da)]
    public async Task GetTtsRequest_NormalizesLanguage(
        string? language,
        string expectedLanguage,
        LangType expectedLangType)
    {
        var ttsRequest = CreateTtsRequest(language: language);
        var queue = new TtsQueueServiceMock();
        var dbFactory = new DbContextFactory();

        var (controller, dbContext) =
            ServiceFactory.CreateTtsController(
                queue, dbFactory.Configure);

        using var db = dbContext;

        var response = await controller.GenerateTts(
            ttsRequest, CancellationToken.None);

        Assert.IsType<AcceptedResult>(response);

        var job = await queue
            .WaitForAddedJobAsync(CancellationToken.None)
            .AsTask()
            .WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(expectedLanguage, job.Request.Lang);

        var savedEntry = Assert.Single(dbContext.TtsQueues);

        Assert.Equal(expectedLangType, savedEntry.Lang);
    }

    [Fact]
    public async Task GetTtsRequest_RejectsMissingOriginApp()
    {
        var ttsRequest = CreateTtsRequest(originApp: null);
        var queue = new TtsQueueServiceMock();
        var dbFactory = new DbContextFactory();

        var (controller, dbContext) =
            ServiceFactory.CreateTtsController(
                queue, dbFactory.Configure);

        using var db = dbContext;

        var exception = await Record.ExceptionAsync(() =>
            controller.GenerateTts(
                ttsRequest, CancellationToken.None));

        Assert.IsType<ArgumentException>(exception);

        Assert.Empty(dbContext.TtsQueues);
    }

    [Theory]
    [InlineData("de")]
    [InlineData("fr")]
    [InlineData("es")]
    public async Task GetTtsRequest_RejectsUnsupportedLanguage(
        string language)
    {
        var ttsRequest = CreateTtsRequest(language: language);
        var queue = new TtsQueueServiceMock();
        var dbFactory = new DbContextFactory();

        var (controller, dbContext) =
            ServiceFactory.CreateTtsController(
                queue, dbFactory.Configure);

        using var db = dbContext;

        var exception = await Record.ExceptionAsync(() =>
            controller.GenerateTts(
                ttsRequest, CancellationToken.None));

        Assert.IsType<InvalidOperationException>(exception);

        Assert.Empty(dbContext.TtsQueues);
    }

    [Fact]
    public async Task GetTtsRequest_RejectsDuplicateTtsId()
    {
        var ttsId = Guid.NewGuid();

        var firstTtsRequest = CreateTtsRequest(ttsId);
        var secondTtsRequest = CreateTtsRequest(ttsId);

        var queue = new TtsQueueServiceMock();
        var dbFactory = new DbContextFactory();

        var (controller, dbContext) =
            ServiceFactory.CreateTtsController(
                queue, dbFactory.Configure);

        using var db = dbContext;

        Assert.Equal(
            firstTtsRequest.TtsID, secondTtsRequest.TtsID);

        var firstResponse = await controller.GenerateTts(
            firstTtsRequest, CancellationToken.None);

        Assert.IsType<AcceptedResult>(firstResponse);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            controller.GenerateTts(
                secondTtsRequest, CancellationToken.None));

        Assert.Single(dbContext.TtsQueues);
    }

    [Fact]
    public async Task GetTtsRequest_ReturnsEmptyResult_WhenCancellationToken()
    {
        var ttsRequest = CreateTtsRequest();
        var queue = new TtsQueueServiceMock();
        var dbFactory = new DbContextFactory();

        var (controller, dbContext) =
            ServiceFactory.CreateTtsController(
                queue, dbFactory.Configure);

        using var db = dbContext;
        using var cts = new CancellationTokenSource();

        cts.Cancel();

        var response = await controller.GenerateTts(
            ttsRequest, cts.Token);

        Assert.IsType<EmptyResult>(response);

        using var verifyDb = dbFactory.CreateDbContext();

        Assert.Empty(verifyDb.TtsQueues);
    }
}
