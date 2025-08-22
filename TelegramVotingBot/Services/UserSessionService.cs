using TelegramVotingBot.Models.Enums;

namespace TelegramVotingBot.Services;

public class UserSessionService
{
    private readonly Dictionary<long, UserState> _states = new();

    public UserState GetState(long chatId) =>
        _states.TryGetValue(chatId, out var state) ? state : UserState.None;

    public void SetState(long chatId, UserState state) =>
        _states[chatId] = state;

    public void ResetState(long chatId) =>
        _states.Remove(chatId);
}
