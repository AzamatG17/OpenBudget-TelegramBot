using Microsoft.EntityFrameworkCore;
using TelegramVotingBot.Data;
using TelegramVotingBot.Interfaces;
using TelegramVotingBot.Models.Entities;
using TelegramVotingBot.Models.Enums;

namespace TelegramVotingBot.Repositories;

public class UserRepository: IUserRepository
{
    private readonly AppDbContext _db;

    public UserRepository(AppDbContext db)
    {
        _db = db;
    }

    public async Task<UserEntity> GetOrCreateAsync(long chatId, CancellationToken ct)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.ChatId == chatId, ct);
        if (user == null)
        {
            user = new UserEntity
            {
                ChatId = chatId,
                State = UserState.AwaitingPhone
            };
            _db.Users.Add(user);
            await _db.SaveChangesAsync(ct);
        }

        return user;
    }

    public async Task UpdateAsync(UserEntity user, CancellationToken ct)
    {
        _db.Users.Update(user);
        await _db.SaveChangesAsync(ct);
    }
}
