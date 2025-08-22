namespace TelegramVotingBot.Interfaces;

public interface IExternalApiService
{
    Task<bool> SendPhoneAsync(string phone, CancellationToken ct);
    Task<string?> SendCodeAsync(string code, CancellationToken ct);
}
