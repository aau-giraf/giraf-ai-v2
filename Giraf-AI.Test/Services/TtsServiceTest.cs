
using System.Net;
using System.Text;
using Giraf_AI.DTOs;
using Giraf_AI.Models;
using Giraf_AI.Services;
using Giraf_AI.Test.TestHelpers;

namespace Giraf_AI.Test.Services;

public class TtsServiceTest
{
    [Fact]
    public async Task ProcessTtsRequestAsync_ReturnsDanishTtsResponse()
    {
        byte[] audioData = [1, 2, 3, 4];

        var daService = ServiceFactory.CreateTtsGenServiceDa(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(audioData)
            });

        var enService = ServiceFactory.CreateTtsGenServiceEn(
            new HttpResponseMessage(HttpStatusCode.InternalServerError));

        var service = ServiceFactory.CreateTtsService(daService, enService);

        var result = await service.ProcessTtsRequestAsync(new TtsRequest
        {
            Text = "Hej verden",
            TtsID = "1234",
            OriginApp = OriginApp.fp,
            Lang = "da"
        });

        Assert.Equal("Hej verden", result.Text);
        Assert.Equal("1234", result.TtsId);

        var audio = Convert.FromBase64String(result.Audio);

        Assert.Equal("RIFF", Encoding.ASCII.GetString(audio, 0, 4));
        Assert.Equal("WAVE", Encoding.ASCII.GetString(audio, 8, 4));
        Assert.Equal(44 + audioData.Length, audio.Length);
        Assert.Equal(audioData, audio[44..]);
    }

    [Fact]
    public async Task ProcessTtsRequestAsync_ReturnsEnglishTtsResponse()
    {
        byte[] audioData = [1, 2, 3, 4];

        var daService = ServiceFactory.CreateTtsGenServiceDa(
            new HttpResponseMessage(HttpStatusCode.InternalServerError));

        var enService = ServiceFactory.CreateTtsGenServiceEn(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(audioData)
            });

        var service = ServiceFactory.CreateTtsService(daService, enService);

        var result = await service.ProcessTtsRequestAsync(new TtsRequest
        {
            Text = "Hello world",
            TtsID = "1234",
            OriginApp = OriginApp.fp,
            Lang = "en"
        });

        Assert.Equal("Hello world", result.Text);
        Assert.Equal("1234", result.TtsId);
        Assert.Equal(Convert.ToBase64String(audioData), result.Audio);
    }

    [Theory]
    [InlineData("da", true)]
    [InlineData("DA", true)]
    [InlineData("Da", true)]
    [InlineData(" da ", true)]
    [InlineData(null, true)]
    [InlineData("en", false)]
    [InlineData("EN", false)]
    [InlineData("En", false)]
    [InlineData(" en ", false)]
    public async Task ProcessTtsRequestAsync_LanguageHandling(
        string? language, bool expectedDanish)
    {
        byte[] audioData = [1, 2, 3, 4];

        var daService = ServiceFactory.CreateTtsGenServiceDa(
            new HttpResponseMessage(
                expectedDanish
                    ? HttpStatusCode.OK
                    : HttpStatusCode.InternalServerError)
            {
                Content = new ByteArrayContent(audioData)
            });

        var enService = ServiceFactory.CreateTtsGenServiceEn(
            new HttpResponseMessage(
                expectedDanish
                    ? HttpStatusCode.InternalServerError
                    : HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(audioData)
            });

        var service = ServiceFactory.CreateTtsService(daService, enService);

        var request = new TtsRequest
        {
            Text = "Hello",
            TtsID = "1234",
            OriginApp = OriginApp.fp,
            Lang = language
        };

        var result = await service.ProcessTtsRequestAsync(request);

        if (expectedDanish)
        {
            var audio = Convert.FromBase64String(result.Audio);

            Assert.Equal(44 + audioData.Length, audio.Length);
            Assert.Equal(audioData, audio[44..]);
        }
        else
        {
            Assert.Equal(Convert.ToBase64String(audioData), result.Audio);
        }
    }

    [Theory]
    [InlineData("de")]
    [InlineData("fr")]
    [InlineData("es")]
    [InlineData("")]
    [InlineData(" ")]
    public async Task ProcessTtsRequestAsync_UnsupportedLanguage_ThrowsNotImplementedException(
        string language)
    {
        var daService = ServiceFactory.CreateTtsGenServiceDa(
            new HttpResponseMessage(HttpStatusCode.OK));

        var enService = ServiceFactory.CreateTtsGenServiceEn(
            new HttpResponseMessage(HttpStatusCode.OK));

        var service = ServiceFactory.CreateTtsService(daService, enService);

        var exception = await Record.ExceptionAsync(() =>
            service.ProcessTtsRequestAsync(new TtsRequest
            {
                Text = "Hello world",
                TtsID = "1234",
                OriginApp = OriginApp.fp,
                Lang = language
            }));

        Assert.IsType<NotImplementedException>(exception);
    }

    [Fact]
    public async Task ProcessTtsRequestAsync_MissingOriginApp_ThrowsInvalidOperationException()
    {
        var daService = ServiceFactory.CreateTtsGenServiceDa(
            new HttpResponseMessage(HttpStatusCode.OK));

        var enService = ServiceFactory.CreateTtsGenServiceEn(
            new HttpResponseMessage(HttpStatusCode.OK));

        var service = ServiceFactory.CreateTtsService(daService, enService);

        var exception = await Record.ExceptionAsync(() =>
            service.ProcessTtsRequestAsync(new TtsRequest
            {
                Text = "Hej verden",
                TtsID = "1234",
                OriginApp = null,
                Lang = "da"
            }));

        Assert.IsType<InvalidOperationException>(exception);
    }

    [Theory]
    [InlineData("da")]
    [InlineData("en")]
    public async Task ProcessTtsRequestAsync_ProviderFailure_ThrowsHttpRequestException(
        string language)
    {
        var daService = ServiceFactory.CreateTtsGenServiceDa(
            new HttpResponseMessage(HttpStatusCode.InternalServerError));

        var enService = ServiceFactory.CreateTtsGenServiceEn(
            new HttpResponseMessage(HttpStatusCode.InternalServerError));

        var service = ServiceFactory.CreateTtsService(daService, enService);

        var exception = await Record.ExceptionAsync(() =>
            service.ProcessTtsRequestAsync(new TtsRequest
            {
                Text = "Hello world",
                TtsID = "1234",
                OriginApp = OriginApp.fp,
                Lang = language
            }));

        var httpException = Assert.IsType<HttpRequestException>(exception);

        Assert.Equal(HttpStatusCode.InternalServerError,
            httpException.StatusCode);
    }
}
