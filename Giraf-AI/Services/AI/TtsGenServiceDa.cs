// Integrates with the Danish speech provider and handles its callback response.
using Giraf_AI.DTOs.Providers.TtsProviderDa;

namespace Giraf_AI.Services.AI;

/// <summary>
/// Calls the Danish text-to-speech provider.
/// </summary>

public class TtsGenServiceDa
{
    private readonly HttpClient _TtsGenerationClient;

    // Initializes a new instance of the TtsGenServiceDa class with an HTTP client factory.
    public TtsGenServiceDa(IHttpClientFactory httpClientFactory)
    {
        _TtsGenerationClient = httpClientFactory.CreateClient("TtsDa");
    }

    public async Task<byte[]> GenerateTtsAsyncDa(string text)
    {
        // Create a request object for the Danish TTS provider with the specified parameters
        var TtsGenerateRequestDa = new TtsProviderRequestDa
        {
            Text = text,
            Speaker = "ida",
            Temperature = 0.8,
            TopP = 0.95,
            TopK = 50,
            MaxTokens = 500,
        };
        
        // Send request to the model container endpoint
        using var response = await _TtsGenerationClient.PostAsJsonAsync("v1/audio/speech", TtsGenerateRequestDa);
        response.EnsureSuccessStatusCode();
        
        return await response.Content.ReadAsByteArrayAsync();
    }
}