using TelegramVotingBot.Interfaces;

namespace TelegramVotingBot.Services;

public class ExternalApiService : IExternalApiService
{
    private readonly ILogger<ExternalApiService> _logger;

    public ExternalApiService(ILogger<ExternalApiService> logger)
    {
        _logger = logger;
    }

    public async Task<bool> SendPhoneAsync(string phone, CancellationToken ct)
    {
        try
        {
            await Task.Delay(1500, ct); // тут запрос к API
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при отправке телефона {Phone}", phone);
            return false;
        }
    }

    public async Task<string?> SendCodeAsync(string code, CancellationToken ct)
    {
        try
        {
            await Task.Delay(1500, ct); // тут запрос к API
            return "FAKE_TOKEN";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка при проверке кода {Code}", code);
            return null;
        }
    }
}
