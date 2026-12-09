using Giraf_AI.DTOs;
using Giraf_AI.Services;
using Giraf_AI.Test.TestHelpers;

namespace Giraf_AI.Test.Services;

public class ImageServiceTest
{
    [Fact]
    public async Task ProcessImageRequestAsync_ValidRequest_ReturnsImageResponse()
    {
        var llmServiceMock = new LlmServiceMock();
        var imageGenServiceMock = new ImageGenServiceMock();

        var service = ServiceFactory.CreateImageService(llmServiceMock, imageGenServiceMock);

        var result = await service.ProcessImageRequestAsync(new ImageRequest
        {
            Prompt = "A Cat",
            ImgID = "1234",
            IdType = "CitizenID",
            MapID = 123,
            OriginApp = "fp"
        }, () => { });

        Assert.Equal("image_data_base64_encoded", result.ImageData);
        Assert.Equal("1234", result.ImgId);
        Assert.Equal("Dansk titel", result.TitleDa);
        Assert.Equal("English title", result.TitleEn);
        Assert.Equal(123, result.CitizenId);
        Assert.Null(result.ClassId);
        Assert.Null(result.OrganizationId);
    }
    
    [Fact]
    public async Task ProcessImageRequestAsync_InappropriateContent_ThrowsContentFilterViolationException()
    {
        var llmServiceMock = new LlmServiceMock
        {
            ContentFilterResponse = "inappropriate"
        };
        var service = ServiceFactory.CreateImageService(llmServiceMock, new ImageGenServiceMock());

        var exception = await Record.ExceptionAsync(() =>
            service.ProcessImageRequestAsync(new ImageRequest
            {
                Prompt = "A Cat",
                ImgID = "1234",
                IdType = "CitizenID",
                MapID = 123,
                OriginApp = "fp"
            }, () => { }));

        Assert.IsType<ContentFilterViolationException>(exception);
    }
    [Theory]
    [InlineData("inappropriate", true)]
    [InlineData("Inappropriate", true)]
    [InlineData("INAPPROPRIATE", true)]
    [InlineData("iappropriate", false)]
    [InlineData("", false)]
    [InlineData("appropriate", false)]
    
    public async Task ProcessImageRequestAsync_ContentFilterResponse_VariesByCaseAsExpected(string input, bool expectedNsfw)
    {
        var llmServiceMock = new LlmServiceMock
        {
            ContentFilterResponse = input
        };
        var service = ServiceFactory.CreateImageService(llmServiceMock, new ImageGenServiceMock());
        
        var request = new ImageRequest
        {
            Prompt = "A Cat",
            ImgID = "1234",
            IdType = "CitizenID",
            MapID = 123,
            OriginApp = "fp"
        };
        
        // Act & Assert
        if (expectedNsfw)
        {
            await Assert.ThrowsAsync<ContentFilterViolationException>(
                () => service.ProcessImageRequestAsync(request, () => { }));
        }
        else
        {
            var result = await service.ProcessImageRequestAsync(request, () => { });
            Assert.NotNull(result);
        }
    }


    
    [Fact]
    public async Task ProcessImageRequestAsync_EmptyContentFilterResponse_HandlesResponse()
    {
        var llmServiceMock = new LlmServiceMock
        {
            ContentFilterResponse = ""
        };
        var service = ServiceFactory.CreateImageService(llmServiceMock, new ImageGenServiceMock());
        
        var exception = await Record.ExceptionAsync(() => 
            service.ProcessImageRequestAsync(new ImageRequest
        {
            Prompt = "A Cat",
            ImgID = "1234",
            IdType = "CitizenID",
            MapID = 123,
            OriginApp = "fp"
        }, () => { }));
    }
    
    [Fact]
    public async Task ProcessImageRequestAsync_NullTranslationResponse_HandlesResponse()
    {
    }
    
    [Fact]
    public async Task ProcessImageRequestAsync_EmptyTranslationResponse_HandlesResponse()
    {
        var llmServiceMock = new LlmServiceMock
        {
            TranslationResponse = string.Empty
        };
        
        var service = ServiceFactory.CreateImageService(llmServiceMock, new ImageGenServiceMock());
        
        var exception = await Record.ExceptionAsync(() =>
            service.ProcessImageRequestAsync(new ImageRequest
            {
                Prompt = "A Cat",
                ImgID = "1234",
                IdType = "CitizenID",
                MapID = 123,
                OriginApp = "fp"
            }, () => { }));
    }
    
}
