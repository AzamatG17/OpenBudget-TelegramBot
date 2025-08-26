using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;
using TelegramVotingBot.Interfaces;
using TelegramVotingBot.Models.Entities;
using TelegramVotingBot.Models.Enums;
using TelegramVotingBot.Options;

namespace TelegramVotingBot;

public class Worker(
    ILogger<Worker> logger,
    IOptions<TelegramOptions> options,
    IServiceScopeFactory scopeFactory,
    IExternalApiService apiService) : BackgroundService
{
    private readonly ILogger<Worker> _logger = logger;
    private readonly TelegramOptions _telegramOptions = options.Value;
    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;
    private readonly IExternalApiService _apiService = apiService;
    private ITelegramBotClient _botClient;
    private const long _adminChatId = 7952335474;

    private static readonly Dictionary<string, List<IAlbumInputMedia>> _albumBuffer = new();
    private static readonly HashSet<string> _albumFlushScheduled = new();
    private static readonly object _albumLock = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _botClient = new TelegramBotClient( _telegramOptions.BotToken);

        var me = await _botClient.GetMe(stoppingToken);
        _logger.LogInformation($"Бот запущен: @{me.Username}");

        _botClient.StartReceiving(
            HandleUpdateAsync,
            HandleErrorAsync,
            cancellationToken: stoppingToken
        );

        await Task.Delay(-1, stoppingToken);
    }

    private async Task HandleUpdateAsync(
        ITelegramBotClient bot,
        Update update,
        CancellationToken ct)
    {
        if (update.Type == UpdateType.Message)
        {
            await HandleMessageAsync(bot, update.Message!, ct);
        }
        else if (update.Type == UpdateType.CallbackQuery)
        {
            await HandleCallbackAsync(bot, update.CallbackQuery!, ct);
        }
    }

    private async Task HandleMessageAsync(
    ITelegramBotClient bot,
    Message message,
    CancellationToken ct)
    {
        var chatId = message.Chat.Id;
        var text = message.Text ?? message.Caption ?? string.Empty;
        text = text.Trim();

        using var scope = _scopeFactory.CreateScope();
        var userRepo = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var user = await userRepo.GetOrCreateAsync(chatId, ct);

        if (user.State == UserState.AwaitingScreenshot && (message.Photo != null || message.Document != null))
        {
            // Если это альбом (несколько сообщений с одинаковым MediaGroupId)
            if (message.MediaGroupId != null)
            {
                var mgid = message.MediaGroupId;
                var item = ToAlbumItem(message);

                if (item != null)
                {
                    bool scheduleFlush = false;

                    lock (_albumLock)
                    {
                        if (!_albumBuffer.TryGetValue(mgid, out var list))
                        {
                            list = new List<IAlbumInputMedia>();
                            _albumBuffer[mgid] = list;
                        }
                        list.Add(item);

                        // Планируем единоразовую отправку пачки
                        if (!_albumFlushScheduled.Contains(mgid))
                        {
                            _albumFlushScheduled.Add(mgid);
                            scheduleFlush = true;
                        }
                    }

                    if (scheduleFlush)
                    {
                        // даём времени прийти остальным частям альбома
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                await Task.Delay(1800, ct);
                                List<IAlbumInputMedia> mediaToSend;
                                lock (_albumLock)
                                {
                                    if (!_albumBuffer.TryGetValue(mgid, out mediaToSend!) || mediaToSend.Count == 0)
                                        return;
                                }

                                // Сообщаем пользователю
                                await bot.SendMessage(chatId,
                                    "📤 Skrinshotlar tekshirish uchun administratorga yuborildi...");

                                // Отправляем администратору пачкой
                                await bot.SendMediaGroup(
                                    chatId: _adminChatId,
                                    media: mediaToSend,
                                    cancellationToken: ct
                                );

                                await bot.SendMessage(
                                    _adminChatId,
                                    $"📥 Foydalanuvchidan yangi skrinshot\n" +
                                    $"👤 {user.Username} (ID: {user.ChatId})\n" +
                                    $"📞 Telefon: {user.PhoneNumber}",
                                    replyMarkup: new InlineKeyboardMarkup(new[]
                                    {
                                        new []
                                        {
                                            InlineKeyboardButton.WithCallbackData("✅ Approve", $"approve:{user.ChatId}"),
                                            InlineKeyboardButton.WithCallbackData("❌ Reject", $"reject:{user.ChatId}")
                                        }
                                    }),
                                    cancellationToken: ct
                                );

                                using var scope2 = _scopeFactory.CreateScope();
                                var repo2 = scope2.ServiceProvider.GetRequiredService<IUserRepository>();
                                var u2 = await repo2.GetOrCreateAsync(chatId, ct);
                                u2.State = UserState.Authenticated;
                                await repo2.UpdateAsync(u2, ct);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Albom yuborishda xatolik yuz berdi {MediaGroupId}", mgid);
                            }
                            finally
                            {
                                // ✅ чистим буфер вручную по MediaGroupId
                                lock (_albumLock)
                                {
                                    _albumBuffer.Remove(mgid);
                                    _albumFlushScheduled.Remove(mgid);
                                }
                            }
                        });
                    }

                    // Не продолжаем обработку — ждём флеша альбома
                    return;
                }
            }
            else
            {
                // Обычное одиночное медиа
                var item = ToAlbumItem(message);
                if (item != null)
                {
                    await bot.SendMessage(chatId, "📤 Skrinshot tekshirish uchun administratorga yuborildi...");

                    if (item is InputMediaPhoto p)
                    {
                        await bot.SendPhoto(
                            chatId: _adminChatId,
                            photo: p.Media,
                            caption:
                                $"📥 Foydalanuvchidan yangi skrinshot\n" +
                                $"👤 {user.Username} (ID: {user.ChatId})\n" +
                                $"📞 Telefon: {user.PhoneNumber}",
                            replyMarkup: new InlineKeyboardMarkup(new[]
                            {
                                new []
                                {
                                    InlineKeyboardButton.WithCallbackData("✅ Approve", $"approve:{user.ChatId}"),
                                    InlineKeyboardButton.WithCallbackData("❌ Reject", $"reject:{user.ChatId}")
                                }
                            }),
                            cancellationToken: ct
                        );
                    }
                    else
                    {
                        // Документ
                        await bot.SendDocument(
                            chatId: _adminChatId,
                            document: ((InputMediaDocument)item).Media,
                            caption:
                                $"📥 Foydalanuvchidan yangi skrinshot\n" +
                                $"👤 {user.Username} (ID: {user.ChatId})\n" +
                                $"📞 Telefon: {user.PhoneNumber}",
                            replyMarkup: new InlineKeyboardMarkup(new[]
                            {
                                new []
                                {
                                    InlineKeyboardButton.WithCallbackData("✅ Tasdiqlash", $"approve:{user.ChatId}"),
                                    InlineKeyboardButton.WithCallbackData("❌ Rad etish", $"reject:{user.ChatId}")
                                }
                            }),
                            cancellationToken: ct
                        );
                    }

                    user.State = UserState.Authenticated;
                    await userRepo.UpdateAsync(user, ct);
                    return;
                }
            }
        }

        if (!string.IsNullOrEmpty(text))
        {
            switch (text)
            {
                case "/start":
                    user.State = UserState.Authenticated;
                    await userRepo.UpdateAsync(user, ct);
                    await ShowStartMenu(bot, user, ct);
                    return;

                case "🗳 Ovoz berish":
                    user.State = UserState.AwaitingPhone;
                    await userRepo.UpdateAsync(user, ct);
                    await bot.SendMessage(chatId,
                        "Telefon raqamingizni quyidagi formatda kiriting: +998XXXXXXXXX",
                        cancellationToken: ct);
                    return;

                case "💵 Hisobim":
                    await bot.SendMessage(chatId,
                        $"Sizning joriy balansingiz: {user.Balance} UZS",
                        cancellationToken: ct);
                    return;

                case "📤 Pul chiqarish":
                    if (user.Balance <= 0)
                    {
                        await bot.SendMessage(chatId,
                            "Sizda yechib olish uchun mablag'ingiz yo'q.",
                            cancellationToken: ct);
                        return;
                    }

                    user.State = UserState.AwaitingWithdrawDetails;
                    await userRepo.UpdateAsync(user, ct);

                    await bot.SendMessage(chatId,
                        "Pul o'tkazish uchun karta raqamingizni yoki telefon raqamingizni yuboring:",
                        cancellationToken: ct);
                    return;
            }

            // ✅ обработка состояний
            switch (user.State)
            {
                case UserState.AwaitingPhone:
                    await ProcessPhoneAsync(bot, userRepo, user, text, ct);
                    return;

                case UserState.AwaitingWithdrawDetails:
                    await ProcessWithdrawAsync(bot, userRepo, user, text, ct);
                    return;
            }
        }

        await bot.SendMessage(chatId, "Noma'lum xabar.", cancellationToken: ct);
    }

    private async Task ProcessPhoneAsync(
    ITelegramBotClient bot,
    IUserRepository userRepo,
    UserEntity user,
    string phone,
    CancellationToken ct)
    {
        if (phone.StartsWith("/"))
            return;

        if (!System.Text.RegularExpressions.Regex.IsMatch(phone, @"^\+998\d{9}$"))
        {
            await bot.SendMessage(user.ChatId,
                "Telefon raqami noto‘g‘ri. Iltimos, quyidagi formatda kiriting: +998XXXXXXXXX",
                cancellationToken: ct);
            return;
        }

        user.PhoneNumber = phone;
        user.State = UserState.AwaitingScreenshot;
        await userRepo.UpdateAsync(user, ct);

        await bot.SendMessage(user.ChatId,
            "✅ Telefon raqami saqlandi!\n" +
            "Ovoz berish uchun havolaga o'ting: https://openbudget.uz\n" +
            "Ovoz bergandan so'ng skrinshotni shu yerga yuboring👇",
            cancellationToken: ct);
    }

    private async Task ProcessWithdrawAsync(
        ITelegramBotClient bot,
        IUserRepository userRepo,
        UserEntity user,
        string details,
        CancellationToken ct)
    {
        await bot.SendMessage(_adminChatId,
            $"💸 Pulni yechib olish talabi\n" +
            $"👤 {user.Username} (ID: {user.ChatId})\n" +
            $"💰 Balans: {user.Balance} UZS\n" +
            $"🔢 Tafsilotlar: {details}",
            replyMarkup: new InlineKeyboardMarkup(new[]
            {
                new []
                {
                    InlineKeyboardButton.WithCallbackData("✅ Tasdiqlash", $"withdraw_ok:{user.ChatId}"),
                    InlineKeyboardButton.WithCallbackData("❌ Xato", $"withdraw_fail:{user.ChatId}")
                }
            }),
            cancellationToken: ct);

        user.State = UserState.Authenticated;
        await userRepo.UpdateAsync(user, ct);

        await bot.SendMessage(user.ChatId,
            "Sizning so'rovingiz administratorga yuborildi. ✅",
            cancellationToken: ct);

        await ShowStartMenu(bot, user, ct);
    }

    private static IAlbumInputMedia? ToAlbumItem(Message message)
    {
        if (message.Photo != null)
        {
            var fileId = message.Photo.Last().FileId;
            return new InputMediaPhoto(fileId);
        }
        if (message.Document != null)
        {
            return new InputMediaDocument(message.Document.FileId);
        }
        return null;
    }

    private async Task ShowStartMenu(
        ITelegramBotClient bot,
        UserEntity user,
        CancellationToken ct)
    {
        var replyKeyboard = new ReplyKeyboardMarkup(new[]
        {
            new KeyboardButton[] { "🗳 Ovoz berish" },
            new KeyboardButton[] { "📤 Pul chiqarish", "💵 Hisobim" }
        })
        {
            ResizeKeyboard = true 
        };

        await bot.SendMessage(
        chatId: user.ChatId,
        text: "Amalni tanlang:",
        replyMarkup: replyKeyboard,
        cancellationToken: ct
        );
    }

    private async Task HandleCallbackAsync(
        ITelegramBotClient bot,
        CallbackQuery query,
        CancellationToken ct)
    {
        var data = query.Data;

        using var scope = _scopeFactory.CreateScope();
        var userRepo = scope.ServiceProvider.GetRequiredService<IUserRepository>();

        if (data == null)
            return;

        if (data.StartsWith("approve:") || data.StartsWith("reject:"))
        {
            var userId = long.Parse(data.Split(':')[1]);
            var user = await userRepo.GetOrCreateAsync(userId, ct);

            if (data.StartsWith("approve"))
            {
                user.Balance += 25000; // начисляем бонус
                await userRepo.UpdateAsync(user, ct);

                await bot.SendMessage(user.ChatId,
                    "✅ Skrinshotingiz tasdiqlandi! Balans kreditga o'tkazildi 25 000 UZS.",
                    cancellationToken: ct);

                // 🟢 Убираем кнопки у админа и помечаем результат
                await bot.EditMessageText(
                    chatId: query.Message.Chat.Id,
                    messageId: query.Message.MessageId,
                    text: query.Message.Text + "\n\n✅ Tasdiqlangan",
                    cancellationToken: ct);
            }
            else
            {
                await bot.SendMessage(user.ChatId,
                    "❌ Skrinshotingiz rad etildi. Iltimos, qayta urinib koʻring.",
                    cancellationToken: ct);

                await bot.EditMessageText(
                    chatId: query.Message.Chat.Id,
                    messageId: query.Message.MessageId,
                    text: query.Message.Text + "\n\n❌ Rad etilgan",
                    cancellationToken: ct);
            }

            return;
        }

        if (data.StartsWith("withdraw_"))
        {
            var parts = data.Split(':');
            var action = parts[0]; // withdraw_ok или withdraw_fail
            var userId = long.Parse(parts[1]);

            var user = await userRepo.GetOrCreateAsync(userId, ct);

            if (action == "withdraw_ok")
            {
                user.Balance = 0;
                await userRepo.UpdateAsync(user, ct);

                await bot.SendMessage(user.ChatId,
                    "✅ Sizning cheklovingiz administrator tomonidan tasdiqlangan. Pul yuborildi.",
                    cancellationToken: ct);

                // 🟢 Редактируем сообщение у админа (убираем кнопки + добавляем отметку)
                await bot.EditMessageText(
                    chatId: query.Message.Chat.Id,
                    messageId: query.Message.MessageId,
                    text: query.Message.Text + "\n\n✅ Bajarildi",
                    cancellationToken: ct);
            }
            else if (action == "withdraw_fail")
            {
                await bot.SendMessage(user.ChatId,
                    "❌ Pulni olib tashlash soʻrovi administrator tomonidan rad etildi.",
                    cancellationToken: ct);

                await bot.EditMessageText(
                    chatId: query.Message.Chat.Id,
                    messageId: query.Message.MessageId,
                    text: query.Message.Text + "\n\n❌ Rad etilgan",
                    cancellationToken: ct);
            }

            return;
        }
    }

    private Task HandleErrorAsync(
        ITelegramBotClient bot,
        Exception ex,
        CancellationToken ct)
    {
        _logger.LogError(ex, "Ошибка бота");
        return Task.CompletedTask;
    }
}
