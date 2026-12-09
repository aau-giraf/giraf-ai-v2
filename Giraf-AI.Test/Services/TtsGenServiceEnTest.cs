using System.Net;
using System.Text.Json;
using Giraf_AI.Services.AI;
using Giraf_AI.Test.TestHelpers;

namespace Giraf_AI.Test.Services;

public class TtsGenServiceEnTest
{
    [Fact]
    public async Task GenerateTtsAsyncEn_ReturnsAudioData()
    {
        // Arrange
        byte[] audioData = [1, 2, 3, 4, 5];

        var httpResponse = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(audioData)
        };

        var service = ServiceFactory.CreateTtsGenServiceEn(httpResponse);

        // Act
        var result = await service.GenerateTtsAsyncEn("Hello world");

        // Assert
        Assert.Equal(audioData, result);
    }

    [Fact]
    public async Task GenerateTtsAsyncEn_EmptyResponseBody_ReturnsEmptyArray()
    {
        // Arrange
        var httpResponse = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(string.Empty)
        };

        var service = ServiceFactory.CreateTtsGenServiceEn(httpResponse);

        // Act
        var result = await service.GenerateTtsAsyncEn("Hello world");

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public async Task GenerateTtsAsyncEn_NoContent_ReturnsEmptyArray()
    {
        // Arrange
        var httpResponse = new HttpResponseMessage(HttpStatusCode.NoContent);

        var service = ServiceFactory.CreateTtsGenServiceEn(httpResponse);

        // Act
        var result = await service.GenerateTtsAsyncEn("Hello world");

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
    public async Task GenerateTtsAsyncEn_UnsuccessfulResponse_ThrowsHttpRequestException(
        HttpStatusCode statusCode)
    {
        // Arrange
        var httpResponse = new HttpResponseMessage(statusCode);

        var service = ServiceFactory.CreateTtsGenServiceEn(httpResponse);

        // Act
        var exception = await Record.ExceptionAsync(
            () => service.GenerateTtsAsyncEn("Hello world"));

        // Assert
        var httpException = Assert.IsType<HttpRequestException>(exception);
        Assert.Equal(statusCode, httpException.StatusCode);
    }

    [Fact]
    public async Task GenerateTtsAsyncEn_NetworkFailure_ThrowsHttpRequestException()
    {
        // Arrange
        var service = ServiceFactory.CreateTtsGenServiceEn(
            () => throw new HttpRequestException("Connection failed"));

        // Act
        var exception = await Record.ExceptionAsync(
            () => service.GenerateTtsAsyncEn("Hello world"));

        // Assert
        Assert.IsType<HttpRequestException>(exception);
    }

    [Fact]
    public async Task GenerateTtsAsyncEn_Timeout_ThrowsOperationCanceledException()
    {
        // Arrange
        var service = ServiceFactory.CreateTtsGenServiceEn(
            () => throw new TaskCanceledException("Request timed out"));

        // Act
        var exception = await Record.ExceptionAsync(
            () => service.GenerateTtsAsyncEn("Hello world"));

        // Assert
        Assert.IsAssignableFrom<OperationCanceledException>(exception);
    }

    [Theory]
    [InlineData("Hello world")]
    [InlineData("How are you?")]
    [InlineData("It's a beautiful day!")]
    public async Task GenerateTtsAsyncEn_ValidText_SendsCorrectRequest(string text)
    {
        // Arrange
        var handler = new RequestCaptureHandler();

        using var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://localhost/")
        };

        var factory = new FakeHttpClientFactory(client);
        var service = new TtsGenServiceEn(factory);

        // Act
        await service.GenerateTtsAsyncEn(text);

        // Assert
        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.Equal("/v1/audio/speech", handler.RequestUri?.AbsolutePath);
        Assert.Equal("application/json", handler.ContentType);

        using var json = JsonDocument.Parse(handler.RequestBody!);

        var payload = json.RootElement;

        Assert.Equal(text, payload.GetProperty("input").GetString());
        Assert.Equal("a", payload.GetProperty("accent").GetString());
        Assert.Equal("f", payload.GetProperty("voice").GetString());
        Assert.Equal("wav", payload.GetProperty("response_format").GetString());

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
