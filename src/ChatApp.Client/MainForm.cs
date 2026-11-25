using System.Net.Sockets;
using ChatApp.Core.Models;
using ChatApp.Core.Networking;

namespace ChatApp.Client;

public sealed class MainForm : Form
{
    private const string EveryoneTarget = "Herkes (Oda)";
    private readonly ChatClientEngine _client = new();

    private readonly TextBox _txtHost = new() { Text = "127.0.0.1", Width = 120 };
    private readonly NumericUpDown _numPort = new() { Minimum = 1024, Maximum = 65535, Value = 5000, Width = 75 };
    private readonly TextBox _txtUsername = new() { PlaceholderText = "Kullanıcı adı", Width = 125 };
    private readonly ComboBox _cmbRoom = new() { Width = 105 };
    private readonly Button _btnConnect = new() { Text = "Bağlan", Width = 95, Height = 28 };
    private readonly Button _btnDisconnect = new() { Text = "Bağlantıyı Kes", Width = 115, Height = 28, Enabled = false };
    private readonly Button _btnChangeRoom = new() { Text = "Odaya Geç", Width = 95, Height = 26, Enabled = false };

    private readonly Label _lblStatus = new()
    {
        Text = "● Bağlı Değil",
        AutoSize = true,
        Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
        ForeColor = Color.Firebrick
    };

    private readonly RichTextBox _rtbMessages = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        BackColor = Color.FromArgb(24, 26, 31),
        ForeColor = Color.Gainsboro,
        Font = new Font("Segoe UI", 10F),
        BorderStyle = BorderStyle.None
    };

    private readonly ListBox _lstUsers = new()
    {
        Dock = DockStyle.Fill,
        IntegralHeight = false,
        Font = new Font("Segoe UI", 9.5F)
    };

    private readonly Label _lblTarget = new()
    {
        Text = "Hedef: Herkes (Genel)",
        AutoSize = true,
        Font = new Font("Segoe UI", 9F, FontStyle.Bold),
        ForeColor = Color.SteelBlue
    };

    private readonly TextBox _txtMessage = new()
    {
        PlaceholderText = "Mesajınızı yazın... (Özel mesaj için sağdan kullanıcı seçin)",
        Enabled = false
    };
    private readonly Button _btnSend = new() { Text = "Mesaj Gönder", AutoSize = true, Height = 30, Padding = new Padding(8, 2, 8, 2), Enabled = false };
    private readonly Button _btnSaveChat = new() { Text = "Geçmişi Kaydet (.txt)", AutoSize = true, Height = 30, Padding = new Padding(6, 2, 6, 2) };
    private readonly Button _btnClearChat = new() { Text = "Temizle", AutoSize = true, Height = 30, Padding = new Padding(6, 2, 6, 2) };

    public MainForm()
    {
        Text = "YMH219 Chat İstemcisi";
        MinimumSize = new Size(880, 560);
        Size = new Size(980, 620);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5F);

        InitializeLayout();
        WireClientEvents();
    }

    private void InitializeLayout()
    {
        _cmbRoom.Items.AddRange(["Genel", "Yazılım", "Sohbet", "Ödev"]);
        _cmbRoom.SelectedIndex = 0;

        var topPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 82,
            Padding = new Padding(12, 8, 12, 6),
            BackColor = Color.FromArgb(243, 245, 249)
        };

        _btnConnect.BackColor = Color.FromArgb(13, 110, 253);
        _btnConnect.ForeColor = Color.White;
        _btnConnect.FlatStyle = FlatStyle.Flat;
        _btnConnect.FlatAppearance.BorderSize = 0;

        _btnDisconnect.BackColor = Color.FromArgb(220, 53, 69);
        _btnDisconnect.ForeColor = Color.White;
        _btnDisconnect.FlatStyle = FlatStyle.Flat;
        _btnDisconnect.FlatAppearance.BorderSize = 0;

        _btnSend.BackColor = Color.FromArgb(25, 135, 84);
        _btnSend.ForeColor = Color.White;
        _btnSend.FlatStyle = FlatStyle.Flat;
        _btnSend.FlatAppearance.BorderSize = 0;

        var connFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 36,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };

        connFlow.Controls.Add(new Label { Text = "Sunucu IP:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
        connFlow.Controls.Add(_txtHost);
        connFlow.Controls.Add(new Label { Text = "Port:", AutoSize = true, Margin = new Padding(8, 6, 4, 0) });
        connFlow.Controls.Add(_numPort);
        connFlow.Controls.Add(new Label { Text = "Kullanıcı Adı:", AutoSize = true, Margin = new Padding(8, 6, 4, 0) });
        connFlow.Controls.Add(_txtUsername);
        connFlow.Controls.Add(_btnConnect);
        connFlow.Controls.Add(_btnDisconnect);

        var statusFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 30,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };
        statusFlow.Controls.Add(_lblStatus);
        statusFlow.Controls.Add(new Label { Text = "  |  Oda:", AutoSize = true, Margin = new Padding(6, 4, 4, 0) });
        statusFlow.Controls.Add(_cmbRoom);
        statusFlow.Controls.Add(_btnChangeRoom);

        topPanel.Controls.Add(connFlow);
        topPanel.Controls.Add(statusFlow);

        // Sohbet mesajları alanı
        var chatGroup = new GroupBox
        {
            Text = "Sohbet Mesajları",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        chatGroup.Controls.Add(_rtbMessages);

        // Sağ panel: Odadaki kullanıcılar
        var usersGroup = new GroupBox
        {
            Text = "Odadaki Kullanıcılar",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        _lstUsers.Items.Add(EveryoneTarget);
        _lstUsers.SelectedIndex = 0;
        usersGroup.Controls.Add(_lstUsers);

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterDistance = 690,
            Padding = new Padding(10)
        };
        split.Panel1.Controls.Add(chatGroup);
        split.Panel2.Controls.Add(usersGroup);

        // Alt mesaj gönderme çubuğu
        var bottomPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 72,
            Padding = new Padding(12, 6, 12, 8),
            BackColor = Color.FromArgb(243, 245, 249)
        };

        var targetBar = new Panel { Dock = DockStyle.Top, Height = 22 };
        targetBar.Controls.Add(_lblTarget);

        var inputBar = new Panel { Dock = DockStyle.Bottom, Height = 34 };
        _txtMessage.Dock = DockStyle.Fill;

        var actionFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };
        actionFlow.Controls.Add(_btnSend);
        actionFlow.Controls.Add(_btnSaveChat);
        actionFlow.Controls.Add(_btnClearChat);

        inputBar.Controls.Add(_txtMessage);
        inputBar.Controls.Add(actionFlow);

        bottomPanel.Controls.Add(inputBar);
        bottomPanel.Controls.Add(targetBar);

        Controls.Add(split);
        Controls.Add(bottomPanel);
        Controls.Add(topPanel);

        _btnConnect.Click += async (_, _) => await ConnectAsync();
        _btnDisconnect.Click += async (_, _) => await DisconnectAsync();
        _btnChangeRoom.Click += async (_, _) => await ChangeRoomAsync();
        _btnSend.Click += async (_, _) => await SendMessageAsync();
        _txtMessage.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await SendMessageAsync();
            }
        };
        _lstUsers.SelectedIndexChanged += (_, _) => UpdateTargetLabel();
        _btnSaveChat.Click += BtnSaveChat_Click;
        _btnClearChat.Click += (_, _) => _rtbMessages.Clear();
        FormClosing += MainForm_FormClosing;
    }

    private void WireClientEvents()
    {
        _client.Connected += () => RunOnUi(() =>
        {
            SetConnectedState(true);
            AppendMessage($"[{DateTime.Now:HH:mm:ss}] [Sistem] Sunucuya bağlanıldı ({_client.CurrentRoom}).", Color.Khaki);
        });

        _client.Disconnected += reason => RunOnUi(() =>
        {
            SetConnectedState(false);
            _lstUsers.Items.Clear();
            _lstUsers.Items.Add(EveryoneTarget);
            _lstUsers.SelectedIndex = 0;
            AppendMessage($"[{DateTime.Now:HH:mm:ss}] [Sistem] {reason}", Color.Khaki);
        });

        _client.MessageReceived += msg => RunOnUi(() =>
        {
            Color color = msg.Type switch
            {
                MessageType.Private => Color.Plum,
                MessageType.Error => Color.Salmon,
                MessageType.System or MessageType.Join or MessageType.Leave or MessageType.RoomChange => Color.Khaki,
                MessageType.Chat when string.Equals(msg.Sender, _client.Username, StringComparison.OrdinalIgnoreCase) => Color.MediumAquamarine,
                _ => Color.Gainsboro
            };
            AppendMessage(msg.FormatForDisplay(), color);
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
            UpdateTargetLabel();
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
        string room = string.IsNullOrWhiteSpace(_cmbRoom.Text) ? "Genel" : _cmbRoom.Text.Trim();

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
            _lblStatus.ForeColor = Color.DarkOrange;

            await _client.ConnectAsync(host, port, username, room);
        }
        catch (SocketException ex)
        {
            SetConnectedState(false);
            MessageBox.Show(
                $"Sunucuya bağlanılamadı:\n{ex.Message}",
                "Bağlantı Hatası",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        catch (Exception ex)
        {
            SetConnectedState(false);
            MessageBox.Show(
                $"Bağlantı sırasında hata oluştu:\n{ex.Message}",
                "Hata",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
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

    private async Task ChangeRoomAsync()
    {
        string room = string.IsNullOrWhiteSpace(_cmbRoom.Text) ? "Genel" : _cmbRoom.Text.Trim();
        try
        {
            await _client.ChangeRoomAsync(room);
            UpdateTargetLabel();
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
            string? selectedTarget = _lstUsers.SelectedItem?.ToString();

            if (text.StartsWith("/pm ", StringComparison.OrdinalIgnoreCase))
            {
                string[] parts = text[4..].Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 2)
                {
                    await _client.SendPrivateMessageAsync(parts[0], parts[1]);
                    return;
                }
            }

            if (!string.IsNullOrEmpty(selectedTarget) && selectedTarget != EveryoneTarget)
            {
                await _client.SendPrivateMessageAsync(selectedTarget, text);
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

    private void SetConnectedState(bool connected)
    {
        _txtHost.Enabled = !connected;
        _numPort.Enabled = !connected;
        _txtUsername.Enabled = !connected;
        _btnConnect.Enabled = !connected;
        _btnDisconnect.Enabled = connected;
        _btnChangeRoom.Enabled = connected;
        _txtMessage.Enabled = connected;
        _btnSend.Enabled = connected;

        _lblStatus.Text = connected ? $"● Bağlı ({_client.Username})" : "● Bağlı Değil";
        _lblStatus.ForeColor = connected ? Color.ForestGreen : Color.Firebrick;
        UpdateTargetLabel();

        if (connected)
        {
            _txtMessage.Focus();
        }
    }

    private void UpdateTargetLabel()
    {
        string? selected = _lstUsers.SelectedItem?.ToString();
        if (!string.IsNullOrEmpty(selected) && selected != EveryoneTarget)
        {
            _lblTarget.Text = $"Hedef: Özel Mesaj -> {selected}";
            _lblTarget.ForeColor = Color.DarkOrchid;
        }
        else
        {
            _lblTarget.Text = $"Hedef: Herkes ({_client.CurrentRoom})";
            _lblTarget.ForeColor = Color.SteelBlue;
        }
    }

    private void AppendMessage(string text, Color color)
    {
        _rtbMessages.SelectionStart = _rtbMessages.TextLength;
        _rtbMessages.SelectionLength = 0;
        _rtbMessages.SelectionColor = color;
        _rtbMessages.AppendText(text + Environment.NewLine);
        _rtbMessages.SelectionColor = _rtbMessages.ForeColor;
        _rtbMessages.ScrollToCaret();
    }

    private void BtnSaveChat_Click(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_rtbMessages.Text))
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
            File.WriteAllText(sfd.FileName, _rtbMessages.Text);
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
        if (_client.IsConnected)
        {
            e.Cancel = true;
            await _client.DisconnectAsync("Uygulama kapatıldı.");
            Close();
        }
    }
}
