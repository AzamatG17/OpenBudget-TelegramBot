using Microsoft.EntityFrameworkCore;
using TelegramVotingBot.Models.Entities;

namespace TelegramVotingBot.Data;

public class AppDbContext : DbContext
{
    public DbSet<UserEntity> Users { get; set; }
    public DbSet<WithdrawalRequest> Withdrawals { get; set; }

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserEntity>()
            .HasKey(u => u.ChatId);

        modelBuilder.Entity<WithdrawalRequest>()
            .HasKey(w => w.Id);
    }
}
