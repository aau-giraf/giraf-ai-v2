
using System.Net;
using System.Text.Json;
using Giraf_AI.Services.AI;
using Giraf_AI.Test.TestHelpers;

namespace Giraf_AI.Test.Services;

public class TtsGenServiceDaTest
{
    [Fact]
    public async Task GenerateTtsAsyncDa_ReturnsAudioData()
    {
        // Arrange
        byte[] audioData = [1, 2, 3, 4, 5];

        var httpResponse = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(audioData)
        };

        var service = ServiceFactory.CreateTtsGenServiceDa(httpResponse);

        // Act
        var result = await service.GenerateTtsAsyncDa("Hej verden");

        // Assert
        Assert.Equal(audioData, result);
    }

    [Fact]
    public async Task GenerateTtsAsyncDa_EmptyResponseBody_ReturnsEmptyArray()
    {
        // Arrange
        var httpResponse = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(string.Empty)
        };

        var service = ServiceFactory.CreateTtsGenServiceDa(httpResponse);

        // Act
        var result = await service.GenerateTtsAsyncDa("Hej verden");

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task GenerateTtsAsyncDa_NoContent_ReturnsEmptyArray()
    {
        // Arrange
        var httpResponse = new HttpResponseMessage(HttpStatusCode.NoContent);

        var service = ServiceFactory.CreateTtsGenServiceDa(httpResponse);

        // Act
        var result = await service.GenerateTtsAsyncDa("Hej verden");

        // Assert
        Assert.Empty(result);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task GenerateTtsAsyncDa_UnsuccessfulResponse_ThrowsHttpRequestException(
        HttpStatusCode statusCode)
    {
        // Arrange
        var httpResponse = new HttpResponseMessage(statusCode);

        var service = ServiceFactory.CreateTtsGenServiceDa(httpResponse);

        // Act
        var exception = await Record.ExceptionAsync(
            () => service.GenerateTtsAsyncDa("Hej verden"));

        // Assert
        var httpException = Assert.IsType<HttpRequestException>(exception);
        Assert.Equal(statusCode, httpException.StatusCode);
    }

    [Fact]
    public async Task GenerateTtsAsyncDa_NetworkFailure_ThrowsHttpRequestException()
    {
        // Arrange
        var service = ServiceFactory.CreateTtsGenServiceDa(
            () => throw new HttpRequestException("Connection failed"));

        // Act
        var exception = await Record.ExceptionAsync(
            () => service.GenerateTtsAsyncDa("Hej verden"));

        // Assert
        Assert.IsType<HttpRequestException>(exception);
    }

    [Fact]
    public async Task GenerateTtsAsyncDa_Timeout_ThrowsOperationCanceledException()
    {
        // Arrange
        var service = ServiceFactory.CreateTtsGenServiceDa(
            () => throw new TaskCanceledException("Request timed out"));

        // Act
        var exception = await Record.ExceptionAsync(
            () => service.GenerateTtsAsyncDa("Hej verden"));

        // Assert
        Assert.IsAssignableFrom<OperationCanceledException>(exception);
    }

    [Theory]
    [InlineData("Hej verden")]
    [InlineData("Æble, øl og ål")]
    [InlineData("Hvordan går det?")]
    public async Task GenerateTtsAsyncDa_ValidText_SendsCorrectRequest(string text)
    {
        // Arrange
        var handler = new RequestCaptureHandler();

        using var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://localhost/")
        };

        var factory = new FakeHttpClientFactory(client);
        var service = new TtsGenServiceDa(factory);

        // Act
        await service.GenerateTtsAsyncDa(text);

        // Assert
        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.Equal("/v1/audio/speech", handler.RequestUri?.AbsolutePath);
        Assert.Equal("application/json", handler.ContentType);

        using var json = JsonDocument.Parse(handler.RequestBody!);

        var payload = json.RootElement;

        Assert.Equal(text, payload.GetProperty("text").GetString());
        Assert.Equal("ida", payload.GetProperty("speaker").GetString());
        Assert.Equal(0.8, payload.GetProperty("temperature").GetDouble());
        Assert.Equal(0.95, payload.GetProperty("top_p").GetDouble());
        Assert.Equal(50, payload.GetProperty("top_k").GetInt32());
        Assert.Equal(500, payload.GetProperty("max_tokens").GetInt32());

        Assert.Equal(1, handler.RequestCount);
    }

    private class RequestCaptureHandler : HttpMessageHandler
    {
        public HttpMethod? Method { get; private set; }
        public Uri? RequestUri { get; private set; }
        public string? RequestBody { get; private set; }
        public string? ContentType { get; private set; }
        public int RequestCount { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;

            Method = request.Method;
            RequestUri = request.RequestUri;
            ContentType = request.Content?.Headers.ContentType?.MediaType;

            RequestBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent([1, 2, 3])
            };
        }
    }
}
