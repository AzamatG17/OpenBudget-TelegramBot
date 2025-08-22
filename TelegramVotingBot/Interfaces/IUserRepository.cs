using TelegramVotingBot.Models.Entities;

namespace TelegramVotingBot.Interfaces;

public interface IUserRepository
{
    Task<UserEntity> GetOrCreateAsync(long chatId, CancellationToken ct);
    Task UpdateAsync(UserEntity user, CancellationToken ct);
}
