using System.Net;
using System.Net.Sockets;
using ChatApp.Core.Models;
using ChatApp.Core.Networking;

namespace ChatApp.Server;

public sealed class MainForm : Form
{
    private readonly ChatServerEngine _server = new();
    private int _messageCount;

    private readonly ComboBox _cmbBindIp = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 145, BackColor = Color.FromArgb(40, 45, 56), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
    private readonly NumericUpDown _numPort = new() { Minimum = 1024, Maximum = 65535, Value = 5000, Width = 78, BackColor = Color.FromArgb(40, 45, 56), ForeColor = Color.White };
    private readonly Button _btnStart = new() { Text = "Sunucuyu Başlat", AutoSize = true, Height = 30, Padding = new Padding(8, 2, 8, 2), Cursor = Cursors.Hand };
    private readonly Button _btnStop = new() { Text = "Sunucuyu Durdur", AutoSize = true, Height = 30, Padding = new Padding(8, 2, 8, 2), Enabled = false, Cursor = Cursors.Hand };
    private readonly Label _lblStatus = new()
    {
        Text = "● DURDURULDU",
        AutoSize = true,
        Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
        ForeColor = Color.FromArgb(248, 113, 113)
    };
    private readonly Label _lblLocalIp = new()
    {
        AutoSize = true,
        ForeColor = Color.FromArgb(148, 163, 184)
    };
    private readonly Label _lblStats = new()
    {
        Text = "Mesaj: 0",
        AutoSize = true,
        ForeColor = Color.FromArgb(147, 197, 253)
    };

    private readonly ListView _lvClients = new()
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        FullRowSelect = true,
        GridLines = false,
        BackColor = Color.FromArgb(24, 26, 31),
        ForeColor = Color.Gainsboro,
        BorderStyle = BorderStyle.None
    };

    private readonly RichTextBox _rtbLogs = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        BackColor = Color.FromArgb(24, 26, 31),
        ForeColor = Color.Gainsboro,
        Font = new Font("Consolas", 9.5F),
        BorderStyle = BorderStyle.None
    };

    private readonly TextBox _txtAnnouncement = new() { PlaceholderText = "Tüm istemcilere sistem duyurusu yazın...", BackColor = Color.FromArgb(40, 45, 56), ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
    private readonly Button _btnSendAnnouncement = new() { Text = "Duyuru Gönder", AutoSize = true, Height = 28, Padding = new Padding(6, 2, 6, 2), BackColor = Color.FromArgb(43, 92, 230), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Enabled = false };
    private readonly Button _btnSaveLogs = new() { Text = "Logları Kaydet (.txt)", AutoSize = true, Height = 28, Padding = new Padding(6, 2, 6, 2), BackColor = Color.FromArgb(55, 65, 81), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
    private readonly Button _btnClearLogs = new() { Text = "Logları Temizle", AutoSize = true, Height = 28, Padding = new Padding(6, 2, 6, 2), BackColor = Color.FromArgb(55, 65, 81), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };

    public MainForm()
    {
        Text = "YMH219 Chat Sunucusu";
        MinimumSize = new Size(920, 580);
        Size = new Size(1040, 650);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(22, 25, 31);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5F);

        InitializeLayout();
        PopulateNetworkInterfaces();
        WireServerEvents();
    }

    private void InitializeLayout()
    {
        var topPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 76,
            Padding = new Padding(12, 10, 12, 8),
            BackColor = Color.FromArgb(30, 34, 42)
        };

        var controlsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true
        };

        _btnStart.BackColor = Color.FromArgb(25, 135, 84);
        _btnStart.ForeColor = Color.White;
        _btnStart.FlatStyle = FlatStyle.Flat;
        _btnStart.FlatAppearance.BorderSize = 0;

        _btnStop.BackColor = Color.FromArgb(220, 53, 69);
        _btnStop.ForeColor = Color.White;
        _btnStop.FlatStyle = FlatStyle.Flat;
        _btnStop.FlatAppearance.BorderSize = 0;

        controlsFlow.Controls.Add(new Label { Text = "Dinleme IP:", AutoSize = true, Margin = new Padding(0, 7, 4, 0) });
        controlsFlow.Controls.Add(_cmbBindIp);
        controlsFlow.Controls.Add(new Label { Text = "Port:", AutoSize = true, Margin = new Padding(10, 7, 4, 0) });
        controlsFlow.Controls.Add(_numPort);
        controlsFlow.Controls.Add(_btnStart);
        controlsFlow.Controls.Add(_btnStop);

        var statusPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 24,
            FlowDirection = FlowDirection.LeftToRight
        };
        statusPanel.Controls.Add(_lblStatus);
        statusPanel.Controls.Add(new Label { Text = " | ", AutoSize = true, ForeColor = Color.Gray });
        statusPanel.Controls.Add(_lblLocalIp);
        statusPanel.Controls.Add(new Label { Text = " | ", AutoSize = true, ForeColor = Color.Gray });
        statusPanel.Controls.Add(_lblStats);

        topPanel.Controls.Add(controlsFlow);
        topPanel.Controls.Add(statusPanel);

        // Bağlı istemciler listesi
        _lvClients.Columns.Add("Kullanıcı Adı", 130);
        _lvClients.Columns.Add("Oda", 95);
        _lvClients.Columns.Add("IP : Port", 145);
        _lvClients.Columns.Add("Bağlantı Zamanı", 115);

        var clientsGroup = new GroupBox
        {
            Text = "Bağlı İstemciler (0)",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(180, 190, 210),
            Padding = new Padding(8)
        };
        clientsGroup.Controls.Add(_lvClients);

        // Log alanı
        var logsGroup = new GroupBox
        {
            Text = "Sunucu Olay ve Mesaj Günlüğü",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(180, 190, 210),
            Padding = new Padding(8)
        };
        logsGroup.Controls.Add(_rtbLogs);

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterDistance = 420,
            Padding = new Padding(10)
        };
        split.Panel1.Controls.Add(clientsGroup);
        split.Panel2.Controls.Add(logsGroup);

        // Alt çubuk: Duyuru ve log kaydetme
        var bottomPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 52,
            Padding = new Padding(12, 8, 12, 8),
            BackColor = Color.FromArgb(30, 34, 42)
        };

        _txtAnnouncement.Dock = DockStyle.Fill;
        var rightButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };
        rightButtons.Controls.Add(_btnSendAnnouncement);
        rightButtons.Controls.Add(_btnSaveLogs);
        rightButtons.Controls.Add(_btnClearLogs);

        bottomPanel.Controls.Add(_txtAnnouncement);
        bottomPanel.Controls.Add(rightButtons);

        Controls.Add(split);
        Controls.Add(bottomPanel);
        Controls.Add(topPanel);

        _btnStart.Click += BtnStart_Click;
        _btnStop.Click += async (_, _) => await StopServerAsync();
        _btnSendAnnouncement.Click += async (_, _) => await SendAnnouncementAsync();
        _txtAnnouncement.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await SendAnnouncementAsync();
            }
        };
        _btnSaveLogs.Click += BtnSaveLogs_Click;
        _btnClearLogs.Click += (_, _) => _rtbLogs.Clear();
        FormClosing += MainForm_FormClosing;
    }

    private void PopulateNetworkInterfaces()
    {
        _cmbBindIp.Items.Add("0.0.0.0 (Tüm Ağlar)");
        _cmbBindIp.Items.Add("127.0.0.1 (Localhost)");
        _cmbBindIp.SelectedIndex = 0;

        try
        {
            string hostName = Dns.GetHostName();
            string[] ipv4s = Dns.GetHostAddresses(hostName)
                .Where(ip => ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                .Select(ip => ip.ToString())
                .ToArray();

            _lblLocalIp.Text = ipv4s.Length > 0
                ? $"Yerel Ağ IP: {string.Join(", ", ipv4s)}"
                : "Yerel Ağ IP: 127.0.0.1";
        }
        catch
        {
            _lblLocalIp.Text = "Yerel Ağ IP: 127.0.0.1";
        }
    }

    private void WireServerEvents()
    {
        _server.ServerStatusChanged += running => RunOnUi(() =>
        {
            _btnStart.Enabled = !running;
            _btnStop.Enabled = running;
            _cmbBindIp.Enabled = !running;
            _numPort.Enabled = !running;
            _btnSendAnnouncement.Enabled = running;

            _lblStatus.Text = running ? "● ÇALIŞIYOR" : "● DURDURULDU";
            _lblStatus.ForeColor = running ? Color.FromArgb(74, 222, 128) : Color.FromArgb(248, 113, 113);

            if (!running)
            {
                RefreshClientsList();
            }
        });

        _server.ClientConnected += _ => RunOnUi(RefreshClientsList);
        _server.ClientDisconnected += _ => RunOnUi(RefreshClientsList);
        _server.ServerLog += text => RunOnUi(() => AppendLog(text, Color.LightSkyBlue));
        _server.MessageLogged += msg => RunOnUi(() =>
        {
            _messageCount++;
            _lblStats.Text = $"Mesaj: {_messageCount}";
            Color color = msg.Type switch
            {
                MessageType.Private => Color.Plum,
                MessageType.Error => Color.Salmon,
                MessageType.System or MessageType.Join or MessageType.Leave or MessageType.RoomChange => Color.Khaki,
                _ => Color.Gainsboro
            };
            AppendLog(msg.FormatForDisplay(), color);
        });
    }

    private void BtnStart_Click(object? sender, EventArgs e)
    {
        try
        {
            IPAddress bindIp = _cmbBindIp.SelectedIndex == 1 ? IPAddress.Loopback : IPAddress.Any;
            int port = (int)_numPort.Value;
            _server.Start(bindIp, port);
        }
        catch (SocketException ex)
        {
            MessageBox.Show(
                $"Sunucu başlatılamadı (Port kullanımda olabilir):\n{ex.Message}",
                "Bağlantı Hatası",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Beklenmeyen bir hata oluştu:\n{ex.Message}",
                "Hata",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private async Task StopServerAsync()
    {
        try
        {
            _btnStop.Enabled = false;
            await _server.StopAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Sunucu durdurulurken hata oluştu:\n{ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task SendAnnouncementAsync()
    {
        string text = _txtAnnouncement.Text.Trim();
        if (string.IsNullOrEmpty(text))
            return;

        _txtAnnouncement.Clear();
        await _server.BroadcastSystemAnnouncementAsync(text);
    }

    private void RefreshClientsList()
    {
        IReadOnlyCollection<ClientInfo> clients = _server.ConnectedClients;
        _lvClients.BeginUpdate();
        _lvClients.Items.Clear();

        foreach (ClientInfo client in clients.OrderBy(c => c.ConnectedAt))
        {
            var item = new ListViewItem(client.Username);
            item.SubItems.Add(client.Room);
            item.SubItems.Add(client.RemoteEndPoint);
            item.SubItems.Add(client.ConnectedAt.ToString("HH:mm:ss"));
            _lvClients.Items.Add(item);
        }

        _lvClients.EndUpdate();

        if (_lvClients.Parent is GroupBox gb)
        {
            gb.Text = $"Bağlı İstemciler ({clients.Count})";
        }
    }

    private void AppendLog(string text, Color color)
    {
        _rtbLogs.SelectionStart = _rtbLogs.TextLength;
        _rtbLogs.SelectionLength = 0;
        _rtbLogs.SelectionColor = color;
        _rtbLogs.AppendText(text + Environment.NewLine);
        _rtbLogs.SelectionColor = _rtbLogs.ForeColor;
        _rtbLogs.ScrollToCaret();
    }

    private void BtnSaveLogs_Click(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_rtbLogs.Text))
        {
            MessageBox.Show("Kaydedilecek log bulunmuyor.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var sfd = new SaveFileDialog
        {
            Filter = "Metin Dosyası (*.txt)|*.txt",
            FileName = $"sunucu-log-{DateTime.Now:yyyyMMdd-HHmmss}.txt"
        };

        if (sfd.ShowDialog() == DialogResult.OK)
        {
            File.WriteAllText(sfd.FileName, _rtbLogs.Text);
            MessageBox.Show("Sunucu logları kaydedildi.", "Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
        if (_server.IsRunning)
        {
            e.Cancel = true;
            await _server.StopAsync();
            Close();
        }
    }
}
