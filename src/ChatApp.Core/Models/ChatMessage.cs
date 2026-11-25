using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChatApp.Core.Models;

/// <summary>
/// İstemci ve sunucu arasındaki protokol mesaj türlerini tanımlar.
/// </summary>
public enum MessageType
{
    Join,
    Leave,
    Chat,
    Private,
    RoomChange,
    UserList,
    Typing,
    System,
    Error
}

/// <summary>
/// TCP üzerinden JSON satırı olarak iletilen sohbet mesajı modeli.
/// </summary>
public sealed class ChatMessage
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public MessageType Type { get; set; }
    public string Sender { get; set; } = string.Empty;
    public string Recipient { get; set; } = string.Empty;
    public string Room { get; set; } = "Genel";
    public string Content { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public List<string>? Users { get; set; }

    public string ToJsonLine() => JsonSerializer.Serialize(this, JsonOptions);

    public static ChatMessage? FromJsonLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return null;

        return JsonSerializer.Deserialize<ChatMessage>(line, JsonOptions);
    }

    public string FormatForDisplay()
    {
        string time = Timestamp.ToString("HH:mm:ss");
        return Type switch
        {
            MessageType.Chat => $"[{time}] {Sender}: {Content}",
            MessageType.Private => $"[{time}] [Özel | {Sender} -> {Recipient}]: {Content}",
            MessageType.System or MessageType.Join or MessageType.Leave or MessageType.RoomChange
                => $"[{time}] [Sistem] {Content}",
            MessageType.Error => $"[{time}] [Hata] {Content}",
            _ => $"[{time}] {Content}"
        };
    }
}
