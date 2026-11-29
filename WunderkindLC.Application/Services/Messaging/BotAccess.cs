namespace WunderkindLC.Application.Services.Messaging;

/// <summary>
/// Who may use the bot (2026-10-13, owner: "login paroli bo'lmagan odam umuman foydalana olmasligi kerak").
///
/// <para>A private chat is LINKED when it has a <c>TelegramRegistration</c> — created by sharing the user's OWN contact
/// (<see cref="PhoneLogin"/>, 2026-11-29) or by signing in inside the «📱 Panel» Mini App
/// (<see cref="TelegramMiniAppLink"/>). An UNLINKED chat may only start the bot, share its contact, open the Panel and
/// re-check the /start subscription. Books, support, one-time codes and every other button need a linked account;
/// anything else gets <see cref="TelegramBotService.GateText"/>. A TYPED phone number never grants access.</para>
/// </summary>
public static class BotAccess
{
    public enum Action
    {
        /// <summary>/start — the greeting with the Panel button.</summary>
        Start,
        /// <summary><c>web_app_data</c> from the Panel (<see cref="TelegramLinkTokens"/>) — how an unlinked chat links.</summary>
        LinkFromPanel,
        /// <summary>A contact message — validated by <see cref="TelegramBotService.OwnContactPhone"/>.</summary>
        Contact,
        /// <summary>Any other message: text, button, photo, document.</summary>
        Message,
        /// <summary>An inline-button press (<c>callback_query</c>).</summary>
        Callback,
    }

    /// <summary>The /start subscription re-check («✅ Tekshirish»); the old phone-flow value behaves the same.</summary>
    public static readonly IReadOnlySet<string> OpenCallbacks = new HashSet<string>(StringComparer.Ordinal)
    {
        "check_sub_start", "check_sub",
    };

    public static bool Allowed(bool linked, Action action, string? callbackData = null) =>
        linked
        || action is Action.Start or Action.LinkFromPanel or Action.Contact
        || (action == Action.Callback && callbackData is not null && OpenCallbacks.Contains(callbackData));
}
