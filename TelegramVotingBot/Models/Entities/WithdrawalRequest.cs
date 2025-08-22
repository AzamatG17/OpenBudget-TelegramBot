using TelegramVotingBot.Models.Enums;

namespace TelegramVotingBot.Models.Entities;

public class WithdrawalRequest
{
    public int Id { get; set; }
    public long UserChatId { get; set; }
    public decimal Amount { get; set; }
    public string Target { get; set; } = string.Empty;
    public WithdrawalStatus Status { get; set; } = WithdrawalStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
