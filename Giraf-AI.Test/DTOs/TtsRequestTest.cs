using System.ComponentModel.DataAnnotations;
using Giraf_AI.DTOs;

using Giraf_AI.Models;

namespace Giraf_AI.Test.DTOs;

public class TtsRequestTest
{
    /// Validates an object against its Data Annotation attributes
    /// and returns a list of any validation errors.
    private static List<ValidationResult> Validate(TtsRequest request)
    {
        var results = new List<ValidationResult>();
        var context = new ValidationContext(request);
        Validator.TryValidateObject(request, context, results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void TtsRequest_PassesValidation()
    {
        var dto = new TtsRequest
        {
            Text = "Hej verden",
            TtsID = "123",
            OriginApp = OriginApp.fp, ///defining the enum (fp or vta)
            Lang = "da" ///We need to distinguish between english and danish
        };

        var results = Validate(dto);

        Assert.Empty(results);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Text_Required_FailsValidation(string? text) ///"?" means that it can contain "null" this allows us to execute without recieving a parameter warning
    {
        var dto = new TtsRequest
        {
            Text = text!, ///"!" says to the compiler that assigning a potentially null value to the non-nullable property is intentional. this allows us to execute while it surpresses potential null assignment warnings. If "Text" were also declared as nullable in "TtsRequest.cs" "!" was not needed
            TtsID = "123",
            OriginApp = OriginApp.fp,
            Lang = "da"
        };

        var results = Validate(dto);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(TtsRequest.Text)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(499)]
    [InlineData(500)]
    public void Text_AtOrBelowMax_IsValid(int length)
    {
        var dto = new TtsRequest
        {
            Text = new string('a', length),
            TtsID = "123",
            OriginApp = OriginApp.fp,
            Lang = "da"
        };

        var results = Validate(dto);

        Assert.DoesNotContain(results, r => r.MemberNames.Contains(nameof(TtsRequest.Text)));
    }

    [Theory]
    [InlineData(501)]
    [InlineData(550)]
    public void Text_AboveMax_IsInvalid(int length)
    {
        var dto = new TtsRequest
        {
            Text = new string('a', length),
            TtsID = "123",
            OriginApp = OriginApp.fp,
            Lang = "da"
        };

        var results = Validate(dto);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(TtsRequest.Text)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void TtsID_Required_FailsValidation(string? ttsID) ///same princip as before just for ttsID
    {
        var dto = new TtsRequest
        {
            Text = "Hej verden",
            TtsID = ttsID!,
            OriginApp = OriginApp.fp,
            Lang = "da"
        };

        var results = Validate(dto);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(TtsRequest.TtsID)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(99)]
    [InlineData(100)]
    public void TtsID_AtOrBelowMax_IsValid(int length)
    {
        var dto = new TtsRequest
        {
            Text = "Hej verden",
            TtsID = new string('a', length),
            OriginApp = OriginApp.fp,
            Lang = "da"
        };

        var results = Validate(dto);

        Assert.DoesNotContain(results, r => r.MemberNames.Contains(nameof(TtsRequest.TtsID)));
    }

    [Theory]
    [InlineData(101)]
    [InlineData(150)]
    public void TtsID_AboveMax_IsInvalid(int length)
    {
        var dto = new TtsRequest
        {
            Text = "Hej verden",
            TtsID = new string('a', length),
            OriginApp = OriginApp.fp,
            Lang = "da"
        };

        var results = Validate(dto);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(TtsRequest.TtsID)));
    }

    [Fact]
    public void OriginApp_Required_FailsValidation()
    {
        var dto = new TtsRequest
        {
            Text = "Hej verden",
            TtsID = "123",
            OriginApp = null, ///it is nullable because of how it is declared in "TtsRequest.cs"
            Lang = "da"
        };

        var results = Validate(dto);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(TtsRequest.OriginApp)));
    }

    [Theory]
    [InlineData(OriginApp.fp)]
    [InlineData(OriginApp.vta)]
    public void OriginApp_AllowedTypes_PassesValidation(OriginApp origin)
    {
        var dto = new TtsRequest
        {
            Text = "Hej verden",
            TtsID = "123",
            OriginApp = origin,
            Lang = "da"
        };

        var results = Validate(dto);

        Assert.DoesNotContain(results, r => r.MemberNames.Contains(nameof(TtsRequest.OriginApp)));
    }

    [Theory]
    [InlineData("da")]
    [InlineData("DA")]
    [InlineData("Da")]
    [InlineData("en")]
    [InlineData("EN")]
    [InlineData("En")]
    public void Lang_AllowedTypes_PassesValidation(string lang)
    {
        var dto = new TtsRequest
        {
            Text = "Hej verden",
            TtsID = "123",
            OriginApp = OriginApp.fp,
            Lang = lang
        };

        var results = Validate(dto);

        Assert.DoesNotContain(results, r => r.MemberNames.Contains(nameof(TtsRequest.Lang)));
    }

    [Theory]
    [InlineData("de")]
    [InlineData("fr")]
    [InlineData("danish")]
    [InlineData("english")]
    [InlineData("da ")]
    [InlineData("daen")]
    [InlineData("enda")]
    [InlineData(" ")]
    public void Lang_RegularExpression_IsInvalid(string lang)
    {
        var dto = new TtsRequest
        {
            Text = "Hej verden",
            TtsID = "123",
            OriginApp = OriginApp.fp,
            Lang = lang
        };

        var results = Validate(dto);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(TtsRequest.Lang)));
    }

    [Fact]
    public void Lang_DefaultValue_IsDanish()
    {
        var dto = new TtsRequest
        {
            Text = "Hej verden",
            TtsID = "123",
            OriginApp = OriginApp.fp
        };

        Assert.Equal("da", dto.Lang);
        Assert.Empty(Validate(dto));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Lang_Optional_PassesValidation(string? lang)
    {
        var dto = new TtsRequest
        {
            Text = "Hej verden",
            TtsID = "123",
            OriginApp = OriginApp.fp,
            Lang = lang ///both the parameter lang and the property Lang are nullable. 
        };

        var results = Validate(dto);

        Assert.DoesNotContain(results, r => r.MemberNames.Contains(nameof(TtsRequest.Lang)));
    }
}
