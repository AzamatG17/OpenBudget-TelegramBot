using TelegramVotingBot.Models.Enums;

namespace TelegramVotingBot.Models.Entities;

public class UserEntity
{
    public long ChatId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? Token { get; set; }
    public UserState State { get; set; } = UserState.AwaitingPhone;
    public decimal Balance { get; set; } = 0m;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
