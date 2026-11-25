using System.Drawing.Drawing2D;
using System.Text;
using ChatApp.Core.Models;

namespace ChatApp.Client.Controls;

/// <summary>
/// Modern sohbet balonları, avatarlar ve sistem bildirimleri çizen özel sohbet akışı kontrolü.
/// </summary>
public sealed class ChatFeedPanel : Panel
{
    private sealed class ChatEntry
    {
        public required ChatMessage Message { get; init; }
        public required bool IsOwn { get; init; }
        public Rectangle Bounds { get; set; }
    }

    private static readonly Color BgColor = Color.FromArgb(22, 25, 31);
    private static readonly Color OwnBubbleColor = Color.FromArgb(43, 92, 230);
    private static readonly Color OtherBubbleColor = Color.FromArgb(42, 47, 61);
    private static readonly Color PrivateOwnColor = Color.FromArgb(109, 48, 168);
    private static readonly Color PrivateOtherColor = Color.FromArgb(74, 38, 106);
    private static readonly Color SystemPillColor = Color.FromArgb(35, 39, 49);
    private static readonly Color ErrorPillColor = Color.FromArgb(78, 32, 38);

    private static readonly Color[] AvatarPalette =
    [
        Color.FromArgb(56, 189, 248),
        Color.FromArgb(52, 211, 153),
        Color.FromArgb(251, 146, 60),
        Color.FromArgb(244, 114, 182),
        Color.FromArgb(167, 139, 250),
        Color.FromArgb(250, 204, 21)
    ];

    private readonly List<ChatEntry> _entries = [];
    private readonly Font _headerFont = new("Segoe UI", 8.2F, FontStyle.Bold);
    private readonly Font _timeFont = new("Segoe UI", 7.8F, FontStyle.Regular);
    private readonly Font _bodyFont = new("Segoe UI", 9.8F, FontStyle.Regular);
    private readonly Font _systemFont = new("Segoe UI", 8.6F, FontStyle.Regular);
    private readonly Font _avatarFont = new("Segoe UI", 9.5F, FontStyle.Bold);

    public ChatFeedPanel()
    {
        DoubleBuffered = true;
        AutoScroll = true;
        BackColor = BgColor;
        Padding = new Padding(14);
    }

    public bool HasMessages => _entries.Count > 0;

    public void AddMessage(ChatMessage message, string currentUsername)
    {
        bool isOwn = !string.IsNullOrWhiteSpace(currentUsername) &&
                     string.Equals(message.Sender, currentUsername, StringComparison.OrdinalIgnoreCase) &&
                     message.Type is MessageType.Chat or MessageType.Private;

        _entries.Add(new ChatEntry
        {
            Message = message,
            IsOwn = isOwn
        });

        RecalculateLayout();
        ScrollToBottom();
        Invalidate();
    }

    public void ClearMessages()
    {
        _entries.Clear();
        AutoScrollMinSize = Size.Empty;
        Invalidate();
    }

    public string ExportPlainText()
    {
        var sb = new StringBuilder();
        foreach (ChatEntry entry in _entries)
        {
            sb.AppendLine(entry.Message.FormatForDisplay());
        }
        return sb.ToString();
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        RecalculateLayout();
        Invalidate();
    }

    private void RecalculateLayout()
    {
        int availableWidth = Math.Max(320, ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 28);
        int maxBubbleWidth = (int)(availableWidth * 0.66);
        int y = 12;

        using Graphics g = CreateGraphics();

        foreach (ChatEntry entry in _entries)
        {
            ChatMessage msg = entry.Message;
            if (IsSystemLike(msg.Type))
            {
                string text = msg.FormatForDisplay();
                Size textSize = TextRenderer.MeasureText(g, text, _systemFont, new Size(availableWidth - 40, 0), TextFormatFlags.WordBreak);
                int h = Math.Max(28, textSize.Height + 12);
                entry.Bounds = new Rectangle(14, y, availableWidth, h);
                y += h + 10;
            }
            else
            {
                string header = msg.Type == MessageType.Private
                    ? $"{msg.Sender}  •  Özel → {msg.Recipient}"
                    : msg.Sender;

                Size headerSize = TextRenderer.MeasureText(g, $"{header}   {msg.Timestamp:HH:mm:ss}", _headerFont);
                Size bodySize = TextRenderer.MeasureText(g, msg.Content, _bodyFont, new Size(maxBubbleWidth - 28, 0), TextFormatFlags.WordBreak);

                int bubbleWidth = Math.Min(maxBubbleWidth, Math.Max(headerSize.Width + 28, bodySize.Width + 28));
                bubbleWidth = Math.Max(130, bubbleWidth);
                int bubbleHeight = 22 + bodySize.Height + 18;

                entry.Bounds = new Rectangle(14, y, bubbleWidth, bubbleHeight);
                y += bubbleHeight + 12;
            }
        }

        AutoScrollMinSize = new Size(0, y + 12);
    }

    private void ScrollToBottom()
    {
        if (AutoScrollMinSize.Height > ClientSize.Height)
        {
            AutoScrollPosition = new Point(0, AutoScrollMinSize.Height - ClientSize.Height);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        int scrollY = AutoScrollPosition.Y;
        int clientWidth = Math.Max(320, ClientSize.Width - 28);

        if (_entries.Count == 0)
        {
            string emptyText = "Sohbet başlatmak için bir odaya katılın ve mesaj yazın.";
            Size sz = TextRenderer.MeasureText(g, emptyText, _bodyFont);
            TextRenderer.DrawText(
                g,
                emptyText,
                _bodyFont,
                new Point((ClientSize.Width - sz.Width) / 2, Math.Max(40, (ClientSize.Height - sz.Height) / 2)),
                Color.FromArgb(120, 130, 150));
            return;
        }

        foreach (ChatEntry entry in _entries)
        {
            Rectangle rect = entry.Bounds;
            rect.Offset(0, scrollY);

            if (rect.Bottom < 0 || rect.Top > ClientSize.Height)
                continue;

            ChatMessage msg = entry.Message;
            if (IsSystemLike(msg.Type))
            {
                DrawSystemPill(g, msg, rect, clientWidth);
            }
            else
            {
                DrawChatBubble(g, entry, rect, clientWidth);
            }
        }
    }

    private void DrawSystemPill(Graphics g, ChatMessage msg, Rectangle rowRect, int clientWidth)
    {
        string text = msg.FormatForDisplay();
        Size textSize = TextRenderer.MeasureText(g, text, _systemFont, new Size(clientWidth - 40, 0), TextFormatFlags.WordBreak);
        int pillWidth = Math.Min(clientWidth, textSize.Width + 28);
        int pillX = 14 + (clientWidth - pillWidth) / 2;
        var pillRect = new Rectangle(pillX, rowRect.Y, pillWidth, rowRect.Height);

        Color fill = msg.Type == MessageType.Error ? ErrorPillColor : SystemPillColor;
        Color fg = msg.Type == MessageType.Error ? Color.FromArgb(255, 165, 165) : Color.FromArgb(215, 195, 130);

        using GraphicsPath path = CreateRoundedRect(pillRect, 12);
        using var brush = new SolidBrush(fill);
        g.FillPath(brush, path);

        TextRenderer.DrawText(
            g,
            text,
            _systemFont,
            pillRect,
            fg,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
    }

    private void DrawChatBubble(Graphics g, ChatEntry entry, Rectangle sizeRect, int clientWidth)
    {
        ChatMessage msg = entry.Message;
        const int avatarSize = 34;
        const int gap = 10;

        int bubbleX = entry.IsOwn
            ? 14 + clientWidth - avatarSize - gap - sizeRect.Width
            : 14 + avatarSize + gap;

        int avatarX = entry.IsOwn
            ? 14 + clientWidth - avatarSize
            : 14;

        var avatarRect = new Rectangle(avatarX, sizeRect.Y, avatarSize, avatarSize);
        var bubbleRect = new Rectangle(bubbleX, sizeRect.Y, sizeRect.Width, sizeRect.Height);

        // Avatar dairesi
        Color avatarColor = GetAvatarColor(msg.Sender);
        using (var avatarBrush = new SolidBrush(avatarColor))
        {
            g.FillEllipse(avatarBrush, avatarRect);
        }

        string initial = string.IsNullOrWhiteSpace(msg.Sender) ? "?" : msg.Sender[..1].ToUpperInvariant();
        TextRenderer.DrawText(
            g,
            initial,
            _avatarFont,
            avatarRect,
            Color.FromArgb(20, 24, 31),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        // Balon arka planı
        Color bubbleColor = msg.Type == MessageType.Private
            ? (entry.IsOwn ? PrivateOwnColor : PrivateOtherColor)
            : (entry.IsOwn ? OwnBubbleColor : OtherBubbleColor);

        using GraphicsPath bubblePath = CreateRoundedRect(bubbleRect, 14);
        using (var bubbleBrush = new SolidBrush(bubbleColor))
        {
            g.FillPath(bubbleBrush, bubblePath);
        }

        if (msg.Type == MessageType.Private)
        {
            using var pen = new Pen(Color.FromArgb(168, 85, 247), 1.2F);
            g.DrawPath(pen, bubblePath);
        }

        // Başlık + zaman
        string header = msg.Type == MessageType.Private
            ? (entry.IsOwn ? $"Sen • 🔒 Özel → {msg.Recipient}" : $"{msg.Sender} • 🔒 Özel")
            : (entry.IsOwn ? "Sen" : msg.Sender);

        Color headerColor = entry.IsOwn ? Color.FromArgb(215, 230, 255) : avatarColor;
        var headerRect = new Rectangle(bubbleRect.X + 14, bubbleRect.Y + 8, bubbleRect.Width - 74, 18);
        TextRenderer.DrawText(g, header, _headerFont, headerRect, headerColor, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

        var timeRect = new Rectangle(bubbleRect.Right - 64, bubbleRect.Y + 8, 52, 18);
        TextRenderer.DrawText(g, msg.Timestamp.ToString("HH:mm:ss"), _timeFont, timeRect, Color.FromArgb(190, 200, 220), TextFormatFlags.Right);

        // Mesaj içeriği
        var bodyRect = new Rectangle(bubbleRect.X + 14, bubbleRect.Y + 28, bubbleRect.Width - 28, bubbleRect.Height - 36);
        TextRenderer.DrawText(g, msg.Content, _bodyFont, bodyRect, Color.White, TextFormatFlags.Left | TextFormatFlags.WordBreak);
    }

    private static bool IsSystemLike(MessageType type) =>
        type is MessageType.System or MessageType.Join or MessageType.Leave or MessageType.RoomChange or MessageType.Error;

    private static Color GetAvatarColor(string name)
    {
        if (string.IsNullOrEmpty(name))
            return AvatarPalette[0];

        int hash = 0;
        foreach (char c in name)
            hash = (hash * 31) + c;

        return AvatarPalette[Math.Abs(hash) % AvatarPalette.Length];
    }

    private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _headerFont.Dispose();
            _timeFont.Dispose();
            _bodyFont.Dispose();
            _systemFont.Dispose();
            _avatarFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
