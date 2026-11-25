using System.Net.Sockets;
using ChatApp.Client.Controls;
using ChatApp.Core.Models;
using ChatApp.Core.Networking;

namespace ChatApp.Client;

public sealed class MainForm : Form
{
    private const string EveryoneTarget = "Herkes (Oda)";
    private static readonly string[] DefaultRooms = ["Genel", "Yazılım", "Sohbet", "Ödev"];
    private static readonly string[] QuickEmojis = ["😀", "😂", "❤️", "👍", "🎉", "🔥", "🚀", "💡"];

    private readonly ChatClientEngine _client = new();
    private readonly System.Windows.Forms.Timer _typingClearTimer = new() { Interval = 2500 };
    private DateTime _lastTypingSent = DateTime.MinValue;
    private string? _privateTarget;

    // Üst bağlantı çubuğu
    private readonly TextBox _txtHost = new() { Text = "127.0.0.1", Width = 115, BackColor = Color.FromArgb(40, 45, 56), ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
    private readonly NumericUpDown _numPort = new() { Minimum = 1024, Maximum = 65535, Value = 5000, Width = 72, BackColor = Color.FromArgb(40, 45, 56), ForeColor = Color.White };
    private readonly TextBox _txtUsername = new() { PlaceholderText = "Kullanıcı adı", Width = 120, BackColor = Color.FromArgb(40, 45, 56), ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
    private readonly Button _btnConnect = CreateStyledButton("Bağlan", Color.FromArgb(43, 92, 230));
    private readonly Button _btnDisconnect = CreateStyledButton("Bağlantıyı Kes", Color.FromArgb(200, 56, 68), enabled: false);
    private readonly Label _lblStatus = new()
    {
        Text = "● Bağlı Değil",
        AutoSize = true,
        Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
        ForeColor = Color.FromArgb(248, 113, 113),
        Margin = new Padding(10, 6, 0, 0)
    };

    // Sol kenar çubuğu: Odalar & Kullanıcılar
    private readonly FlowLayoutPanel _roomsFlow = new() { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
    private readonly List<Button> _roomButtons = [];
    private readonly TextBox _txtCustomRoom = new() { PlaceholderText = "Özel oda adı...", BackColor = Color.FromArgb(40, 45, 56), ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
    private readonly Button _btnJoinCustomRoom = CreateStyledButton("Katıl", Color.FromArgb(55, 65, 81), enabled: false);
    private readonly ListBox _lstUsers = new()
    {
        Dock = DockStyle.Fill,
        BackColor = Color.FromArgb(27, 30, 38),
        ForeColor = Color.Gainsboro,
        BorderStyle = BorderStyle.None,
        DrawMode = DrawMode.OwnerDrawFixed,
        ItemHeight = 32,
        Font = new Font("Segoe UI", 9.5F)
    };

    // Merkez sohbet alanı
    private readonly Label _lblRoomTitle = new()
    {
        Text = "# Genel",
        AutoSize = true,
        Font = new Font("Segoe UI", 12F, FontStyle.Bold),
        ForeColor = Color.White
    };
    private readonly Label _lblRoomSubtitle = new()
    {
        Text = "Oda sohbeti — Herkese açık",
        AutoSize = true,
        Font = new Font("Segoe UI", 8.8F),
        ForeColor = Color.FromArgb(148, 163, 184)
    };
    private readonly ChatFeedPanel _chatFeed = new();
    private readonly Label _lblTyping = new()
    {
        Text = "",
        AutoSize = true,
        Font = new Font("Segoe UI", 8.5F, FontStyle.Italic),
        ForeColor = Color.FromArgb(147, 197, 253)
    };
    private readonly Button _btnClearPrivate = CreateStyledButton("✕ Özel Modu Kapat", Color.FromArgb(109, 48, 168), enabled: true);

    private readonly TextBox _txtMessage = new()
    {
        PlaceholderText = "Mesajınızı yazın... (Enter ile gönder, /pm <kullanıcı> <mesaj>)",
        BackColor = Color.FromArgb(40, 45, 56),
        ForeColor = Color.White,
        BorderStyle = BorderStyle.FixedSingle,
        Font = new Font("Segoe UI", 10.5F),
        Enabled = false
    };
    private readonly Button _btnSend = CreateStyledButton("Gönder ➤", Color.FromArgb(22, 163, 74), enabled: false);
    private readonly Button _btnSaveChat = CreateStyledButton("Kaydet (.txt)", Color.FromArgb(55, 65, 81));
    private readonly Button _btnClearChat = CreateStyledButton("Temizle", Color.FromArgb(55, 65, 81));

    public MainForm()
    {
        Text = "YMH219 Chat İstemcisi";
        MinimumSize = new Size(960, 620);
        Size = new Size(1080, 680);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(22, 25, 31);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5F);

        InitializeLayout();
        WireClientEvents();
    }

    private void InitializeLayout()
    {
        // Üst bağlantı paneli
        var topPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 56,
            Padding = new Padding(14, 11, 14, 10),
            BackColor = Color.FromArgb(30, 34, 42)
        };

        var connFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };

        var brandLabel = new Label
        {
            Text = "💬 YMH219 Chat",
            AutoSize = true,
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            ForeColor = Color.FromArgb(96, 165, 250),
            Margin = new Padding(0, 4, 16, 0)
        };

        connFlow.Controls.Add(brandLabel);
        connFlow.Controls.Add(CreateHeaderLabel("IP:"));
        connFlow.Controls.Add(_txtHost);
        connFlow.Controls.Add(CreateHeaderLabel("Port:"));
        connFlow.Controls.Add(_numPort);
        connFlow.Controls.Add(CreateHeaderLabel("Kullanıcı:"));
        connFlow.Controls.Add(_txtUsername);
        connFlow.Controls.Add(_btnConnect);
        connFlow.Controls.Add(_btnDisconnect);
        connFlow.Controls.Add(_lblStatus);
        topPanel.Controls.Add(connFlow);

        // Sol kenar çubuğu (Odalar + Kullanıcılar)
        var sidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = 235,
            BackColor = Color.FromArgb(27, 30, 38),
            Padding = new Padding(12)
        };

        var lblRoomsHeader = new Label
        {
            Text = "ODALAR",
            Dock = DockStyle.Top,
            Height = 24,
            Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
            ForeColor = Color.FromArgb(148, 163, 184)
        };

        foreach (string room in DefaultRooms)
        {
            var btn = new Button
            {
                Text = $"#  {room}",
                Tag = room,
                Width = 208,
                Height = 32,
                FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 0, 0),
                Margin = new Padding(0, 2, 0, 2),
                Cursor = Cursors.Hand,
                Enabled = false
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += async (_, _) => await SwitchToRoomAsync((string)btn.Tag!);
            _roomButtons.Add(btn);
            _roomsFlow.Controls.Add(btn);
        }
        HighlightActiveRoom("Genel");

        var customRoomPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 38,
            Padding = new Padding(0, 5, 0, 5)
        };
        _txtCustomRoom.Dock = DockStyle.Fill;
        _btnJoinCustomRoom.Dock = DockStyle.Right;
        _btnJoinCustomRoom.Width = 58;
        customRoomPanel.Controls.Add(_txtCustomRoom);
        customRoomPanel.Controls.Add(_btnJoinCustomRoom);

        var lblUsersHeader = new Label
        {
            Text = "ODADAKİ KULLANICILAR",
            Dock = DockStyle.Top,
            Height = 28,
            Padding = new Padding(0, 10, 0, 0),
            Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
            ForeColor = Color.FromArgb(148, 163, 184)
        };

        _lstUsers.Items.Add(EveryoneTarget);
        _lstUsers.SelectedIndex = 0;
        _lstUsers.DrawItem += LstUsers_DrawItem;

        sidebar.Controls.Add(_lstUsers);
        sidebar.Controls.Add(lblUsersHeader);
        sidebar.Controls.Add(customRoomPanel);
        sidebar.Controls.Add(_roomsFlow);
        sidebar.Controls.Add(lblRoomsHeader);

        // Sohbet üst başlığı
        var chatHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = 66,
            BackColor = Color.FromArgb(26, 30, 38),
            Padding = new Padding(16, 6, 16, 6)
        };

        var titleStack = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false
        };
        titleStack.Controls.Add(_lblRoomTitle);
        titleStack.Controls.Add(_lblRoomSubtitle);

        var headerActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 10, 0, 0)
        };
        headerActions.Controls.Add(_btnSaveChat);
        headerActions.Controls.Add(_btnClearChat);

        chatHeader.Controls.Add(titleStack);
        chatHeader.Controls.Add(headerActions);

        // Alt giriş bölgesi: Yazıyor bildirimi + Emoji çubuğu + Mesaj girişi
        var bottomContainer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 104,
            BackColor = Color.FromArgb(26, 30, 38),
            Padding = new Padding(14, 6, 14, 10)
        };

        var metaRow = new Panel { Dock = DockStyle.Top, Height = 24 };
        _lblTyping.Dock = DockStyle.Left;
        _btnClearPrivate.Dock = DockStyle.Right;
        _btnClearPrivate.Visible = false;
        metaRow.Controls.Add(_lblTyping);
        metaRow.Controls.Add(_btnClearPrivate);

        var emojiRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 28,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };
        foreach (string emoji in QuickEmojis)
        {
            var emojiBtn = new Button
            {
                Text = emoji,
                Width = 32,
                Height = 24,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(35, 40, 50),
                ForeColor = Color.White,
                Margin = new Padding(0, 1, 4, 1),
                Cursor = Cursors.Hand
            };
            emojiBtn.FlatAppearance.BorderSize = 0;
            emojiBtn.Click += (_, _) =>
            {
                if (_txtMessage.Enabled)
                {
                    _txtMessage.AppendText(emoji);
                    _txtMessage.Focus();
                }
            };
            emojiRow.Controls.Add(emojiBtn);
        }

        var inputRow = new Panel { Dock = DockStyle.Bottom, Height = 34 };
        _txtMessage.Dock = DockStyle.Fill;
        _btnSend.Dock = DockStyle.Right;
        _btnSend.Width = 110;
        inputRow.Controls.Add(_txtMessage);
        inputRow.Controls.Add(_btnSend);

        bottomContainer.Controls.Add(inputRow);
        bottomContainer.Controls.Add(emojiRow);
        bottomContainer.Controls.Add(metaRow);

        _chatFeed.Dock = DockStyle.Fill;

        var mainArea = new Panel { Dock = DockStyle.Fill };
        mainArea.Controls.Add(_chatFeed);
        mainArea.Controls.Add(bottomContainer);
        mainArea.Controls.Add(chatHeader);

        Controls.Add(mainArea);
        Controls.Add(sidebar);
        Controls.Add(topPanel);

        // Olay bağlantıları
        _btnConnect.Click += async (_, _) => await ConnectAsync();
        _btnDisconnect.Click += async (_, _) => await DisconnectAsync();
        _btnJoinCustomRoom.Click += async (_, _) =>
        {
            string room = _txtCustomRoom.Text.Trim();
            if (!string.IsNullOrEmpty(room))
            {
                _txtCustomRoom.Clear();
                await SwitchToRoomAsync(room);
            }
        };
        _btnSend.Click += async (_, _) => await SendMessageAsync();
        _btnClearPrivate.Click += (_, _) =>
        {
            _privateTarget = null;
            _lstUsers.SelectedIndex = 0;
            UpdateTargetDisplay();
        };
        _txtMessage.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await SendMessageAsync();
            }
        };
        _txtMessage.TextChanged += async (_, _) => await NotifyTypingAsync();
        _lstUsers.SelectedIndexChanged += (_, _) =>
        {
            string? sel = _lstUsers.SelectedItem?.ToString();
            _privateTarget = !string.IsNullOrEmpty(sel) && sel != EveryoneTarget ? sel : null;
            UpdateTargetDisplay();
        };
        _btnSaveChat.Click += BtnSaveChat_Click;
        _btnClearChat.Click += (_, _) => _chatFeed.ClearMessages();
        _typingClearTimer.Tick += (_, _) =>
        {
            _lblTyping.Text = string.Empty;
            _typingClearTimer.Stop();
        };
        FormClosing += MainForm_FormClosing;
    }

    private void WireClientEvents()
    {
        _client.Connected += () => RunOnUi(() =>
        {
            SetConnectedState(true);
            _chatFeed.AddMessage(new ChatMessage
            {
                Type = MessageType.System,
                Sender = "Sistem",
                Content = $"Sunucuya bağlanıldı ({_client.CurrentRoom} odası).",
                Timestamp = DateTime.Now
            }, _client.Username);
        });

        _client.Disconnected += reason => RunOnUi(() =>
        {
            SetConnectedState(false);
            _lstUsers.Items.Clear();
            _lstUsers.Items.Add(EveryoneTarget);
            _lstUsers.SelectedIndex = 0;
            _privateTarget = null;
            _lblTyping.Text = string.Empty;
            _chatFeed.AddMessage(new ChatMessage
            {
                Type = MessageType.System,
                Sender = "Sistem",
                Content = reason,
                Timestamp = DateTime.Now
            }, _client.Username);
        });

        _client.MessageReceived += msg => RunOnUi(() =>
        {
            if (!string.Equals(msg.Sender, _client.Username, StringComparison.OrdinalIgnoreCase))
            {
                _lblTyping.Text = string.Empty;
                _typingClearTimer.Stop();
            }
            _chatFeed.AddMessage(msg, _client.Username);
        });

        _client.TypingReceived += sender => RunOnUi(() =>
        {
            _lblTyping.Text = $"✍️ {sender} yazıyor...";
            _typingClearTimer.Stop();
            _typingClearTimer.Start();
        });

        _client.UserListUpdated += users => RunOnUi(() =>
        {
            string? previousSelection = _lstUsers.SelectedItem?.ToString();
            _lstUsers.BeginUpdate();
            _lstUsers.Items.Clear();
            _lstUsers.Items.Add(EveryoneTarget);

            foreach (string user in users)
            {
                if (!string.Equals(user, _client.Username, StringComparison.OrdinalIgnoreCase))
                {
                    _lstUsers.Items.Add(user);
                }
            }

            int idx = previousSelection is not null ? _lstUsers.Items.IndexOf(previousSelection) : 0;
            _lstUsers.SelectedIndex = idx >= 0 ? idx : 0;
            _lstUsers.EndUpdate();
            UpdateTargetDisplay();
        });

        _client.ErrorOccurred += error => RunOnUi(() =>
        {
            MessageBox.Show(error, "Sunucu Uyarısı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        });
    }

    private async Task ConnectAsync()
    {
        string host = _txtHost.Text.Trim();
        int port = (int)_numPort.Value;
        string username = _txtUsername.Text.Trim();

        if (string.IsNullOrWhiteSpace(host))
        {
            MessageBox.Show("Lütfen sunucu IP adresini girin.", "Eksik Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(username))
        {
            MessageBox.Show("Lütfen bir kullanıcı adı girin.", "Eksik Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _txtUsername.Focus();
            return;
        }

        try
        {
            _btnConnect.Enabled = false;
            _lblStatus.Text = "● Bağlanıyor...";
            _lblStatus.ForeColor = Color.FromArgb(250, 204, 21);

            await _client.ConnectAsync(host, port, username, "Genel");
        }
        catch (SocketException ex)
        {
            SetConnectedState(false);
            MessageBox.Show($"Sunucuya bağlanılamadı:\n{ex.Message}", "Bağlantı Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch (Exception ex)
        {
            SetConnectedState(false);
            MessageBox.Show($"Bağlantı sırasında hata oluştu:\n{ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task DisconnectAsync()
    {
        try
        {
            _btnDisconnect.Enabled = false;
            await _client.DisconnectAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Bağlantı kesilirken hata oluştu:\n{ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task SwitchToRoomAsync(string room)
    {
        if (!_client.IsConnected)
            return;

        try
        {
            await _client.ChangeRoomAsync(room);
            HighlightActiveRoom(room);
            _privateTarget = null;
            UpdateTargetDisplay();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Oda değiştirilemedi:\n{ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task SendMessageAsync()
    {
        string text = _txtMessage.Text.Trim();
        if (string.IsNullOrEmpty(text))
            return;

        try
        {
            _txtMessage.Clear();

            if (text.StartsWith("/pm ", StringComparison.OrdinalIgnoreCase))
            {
                string[] parts = text[4..].Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 2)
                {
                    await _client.SendPrivateMessageAsync(parts[0], parts[1]);
                    return;
                }
            }

            if (!string.IsNullOrEmpty(_privateTarget))
            {
                await _client.SendPrivateMessageAsync(_privateTarget, text);
            }
            else
            {
                await _client.SendChatMessageAsync(text);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Mesaj gönderilemedi:\n{ex.Message}", "Gönderim Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task NotifyTypingAsync()
    {
        if (!_client.IsConnected || string.IsNullOrWhiteSpace(_txtMessage.Text))
            return;

        if ((DateTime.UtcNow - _lastTypingSent).TotalMilliseconds < 1500)
            return;

        _lastTypingSent = DateTime.UtcNow;
        await _client.SendTypingAsync();
    }

    private void SetConnectedState(bool connected)
    {
        _txtHost.Enabled = !connected;
        _numPort.Enabled = !connected;
        _txtUsername.Enabled = !connected;
        _btnConnect.Enabled = !connected;
        _btnDisconnect.Enabled = connected;
        _txtMessage.Enabled = connected;
        _btnSend.Enabled = connected;
        _btnJoinCustomRoom.Enabled = connected;

        foreach (Button btn in _roomButtons)
            btn.Enabled = connected;

        _lblStatus.Text = connected ? $"● Bağlı ({_client.Username})" : "● Bağlı Değil";
        _lblStatus.ForeColor = connected ? Color.FromArgb(74, 222, 128) : Color.FromArgb(248, 113, 113);

        HighlightActiveRoom(connected ? _client.CurrentRoom : "Genel");
        UpdateTargetDisplay();

        if (connected)
            _txtMessage.Focus();
    }

    private void HighlightActiveRoom(string activeRoom)
    {
        foreach (Button btn in _roomButtons)
        {
            bool isActive = string.Equals((string?)btn.Tag, activeRoom, StringComparison.OrdinalIgnoreCase);
            btn.BackColor = isActive ? Color.FromArgb(43, 92, 230) : Color.FromArgb(33, 37, 47);
            btn.ForeColor = isActive ? Color.White : Color.FromArgb(180, 190, 210);
            btn.Font = new Font("Segoe UI", 9.5F, isActive ? FontStyle.Bold : FontStyle.Regular);
        }
    }

    private void UpdateTargetDisplay()
    {
        _lblRoomTitle.Text = $"# {_client.CurrentRoom}";

        if (!string.IsNullOrEmpty(_privateTarget))
        {
            _lblRoomSubtitle.Text = $"🔒 Özel Mesaj Modu → {_privateTarget}";
            _lblRoomSubtitle.ForeColor = Color.FromArgb(216, 180, 254);
            _btnClearPrivate.Visible = true;
        }
        else
        {
            _lblRoomSubtitle.Text = $"Oda sohbeti — {_client.CurrentRoom} odasındaki herkese açık";
            _lblRoomSubtitle.ForeColor = Color.FromArgb(148, 163, 184);
            _btnClearPrivate.Visible = false;
        }
    }

    private void LstUsers_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _lstUsers.Items.Count)
            return;

        string text = _lstUsers.Items[e.Index]?.ToString() ?? string.Empty;
        bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        bool isEveryone = text == EveryoneTarget;

        Color bg = isSelected ? Color.FromArgb(45, 53, 72) : Color.FromArgb(27, 30, 38);
        using var bgBrush = new SolidBrush(bg);
        e.Graphics.FillRectangle(bgBrush, e.Bounds);

        string display = isEveryone ? "🌐  Herkes (Oda)" : $"●  {text}";
        Color fg = isEveryone
            ? Color.FromArgb(147, 197, 253)
            : Color.FromArgb(134, 239, 172);

        TextRenderer.DrawText(
            e.Graphics,
            display,
            _lstUsers.Font,
            new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height),
            fg,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    private void BtnSaveChat_Click(object? sender, EventArgs e)
    {
        if (!_chatFeed.HasMessages)
        {
            MessageBox.Show("Kaydedilecek mesaj geçmişi bulunmuyor.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var sfd = new SaveFileDialog
        {
            Filter = "Metin Dosyası (*.txt)|*.txt",
            FileName = $"sohbet-gecmisi-{DateTime.Now:yyyyMMdd-HHmmss}.txt"
        };

        if (sfd.ShowDialog() == DialogResult.OK)
        {
            File.WriteAllText(sfd.FileName, _chatFeed.ExportPlainText());
            MessageBox.Show("Mesaj geçmişi kaydedildi.", "Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void RunOnUi(Action action)
    {
        if (IsDisposed)
            return;

        if (InvokeRequired)
            BeginInvoke(action);
        else
            action();
    }

    private async void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        _typingClearTimer.Stop();
        if (_client.IsConnected)
        {
            e.Cancel = true;
            await _client.DisconnectAsync("Uygulama kapatıldı.");
            Close();
        }
    }

    private static Label CreateHeaderLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = Color.FromArgb(180, 190, 210),
        Margin = new Padding(6, 6, 4, 0)
    };

    private static Button CreateStyledButton(string text, Color backColor, bool enabled = true)
    {
        var btn = new Button
        {
            Text = text,
            AutoSize = true,
            Height = 28,
            Padding = new Padding(8, 2, 8, 2),
            BackColor = backColor,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Enabled = enabled
        };
        btn.FlatAppearance.BorderSize = 0;
        return btn;
    }
}
