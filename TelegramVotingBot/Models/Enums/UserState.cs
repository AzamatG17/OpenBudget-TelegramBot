namespace TelegramVotingBot.Models.Enums;

public enum UserState
{
    None,
    AwaitingPhone,
    AwaitingCode,
    Authenticated,
    AwaitingScreenshot,
    AwaitingWithdrawDetails
}
