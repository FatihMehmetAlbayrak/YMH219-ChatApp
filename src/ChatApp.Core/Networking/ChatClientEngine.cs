using System.Net.Sockets;
using System.Text;
using ChatApp.Core.Models;

namespace ChatApp.Core.Networking;

/// <summary>
/// Asenkron TCP sohbet istemcisi motoru.
/// </summary>
public sealed class ChatClientEngine : IDisposable
{
    private TcpClient? _tcpClient;
    private StreamReader? _reader;
    private StreamWriter? _writer;
    private CancellationTokenSource? _cts;
    private Task? _receiveTask;
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    public bool IsConnected => _tcpClient?.Connected == true;
    public string Username { get; private set; } = string.Empty;
    public string CurrentRoom { get; private set; } = "Genel";

    public event Action? Connected;
    public event Action<string>? Disconnected;
    public event Action<ChatMessage>? MessageReceived;
    public event Action<IReadOnlyList<string>>? UserListUpdated;
    public event Action<string>? TypingReceived;
    public event Action<string>? ErrorOccurred;

    public async Task ConnectAsync(string host, int port, string username, string room = "Genel")
    {
        if (IsConnected)
            throw new InvalidOperationException("Zaten sunucuya bağlısınız.");

        if (string.IsNullOrWhiteSpace(host))
            throw new ArgumentException("Sunucu adresi boş olamaz.", nameof(host));

        if (port is < 1 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(port), "Port 1 ile 65535 arasında olmalıdır.");

        if (string.IsNullOrWhiteSpace(username))
            throw new ArgumentException("Kullanıcı adı boş olamaz.", nameof(username));

        Username = username.Trim();
        CurrentRoom = string.IsNullOrWhiteSpace(room) ? "Genel" : room.Trim();

        _tcpClient = new TcpClient();
        await _tcpClient.ConnectAsync(host.Trim(), port).ConfigureAwait(false);

        NetworkStream stream = _tcpClient.GetStream();
        _reader = new StreamReader(stream, new UTF8Encoding(false), leaveOpen: true);
        _writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
        _cts = new CancellationTokenSource();

        var joinMsg = new ChatMessage
        {
            Type = MessageType.Join,
            Sender = Username,
            Room = CurrentRoom,
            Timestamp = DateTime.Now
        };
        await SendInternalAsync(joinMsg, _cts.Token).ConfigureAwait(false);

        Connected?.Invoke();
        _receiveTask = Task.Run(() => ReceiveLoopAsync(_cts.Token));
    }

    public async Task SendChatMessageAsync(string content)
    {
        if (!IsConnected || _cts is null)
            throw new InvalidOperationException("Sunucuya bağlı değilsiniz.");

        if (string.IsNullOrWhiteSpace(content))
            return;

        var msg = new ChatMessage
        {
            Type = MessageType.Chat,
            Sender = Username,
            Room = CurrentRoom,
            Content = content.Trim(),
            Timestamp = DateTime.Now
        };

        await SendInternalAsync(msg, _cts.Token).ConfigureAwait(false);
    }

    public async Task SendPrivateMessageAsync(string recipient, string content)
    {
        if (!IsConnected || _cts is null)
            throw new InvalidOperationException("Sunucuya bağlı değilsiniz.");

        if (string.IsNullOrWhiteSpace(recipient) || string.IsNullOrWhiteSpace(content))
            return;

        var msg = new ChatMessage
        {
            Type = MessageType.Private,
            Sender = Username,
            Recipient = recipient.Trim(),
            Room = CurrentRoom,
            Content = content.Trim(),
            Timestamp = DateTime.Now
        };

        await SendInternalAsync(msg, _cts.Token).ConfigureAwait(false);
    }

    public async Task ChangeRoomAsync(string newRoom)
    {
        if (!IsConnected || _cts is null)
            throw new InvalidOperationException("Sunucuya bağlı değilsiniz.");

        if (string.IsNullOrWhiteSpace(newRoom))
            return;

        CurrentRoom = newRoom.Trim();
        var msg = new ChatMessage
        {
            Type = MessageType.RoomChange,
            Sender = Username,
            Room = CurrentRoom,
            Timestamp = DateTime.Now
        };

        await SendInternalAsync(msg, _cts.Token).ConfigureAwait(false);
    }

    public async Task SendTypingAsync()
    {
        if (!IsConnected || _cts is null)
            return;

        var msg = new ChatMessage
        {
            Type = MessageType.Typing,
            Sender = Username,
            Room = CurrentRoom,
            Timestamp = DateTime.Now
        };

        try
        {
            await SendInternalAsync(msg, _cts.Token).ConfigureAwait(false);
        }
        catch
        {
            // Yazıyor bildirimi gönderilemezse yoksay.
        }
    }

    public async Task DisconnectAsync(string reason = "Kullanıcı bağlantıyı kesti.")
    {
        if (_cts is null)
            return;

        try
        {
            if (IsConnected)
            {
                var leaveMsg = new ChatMessage
                {
                    Type = MessageType.Leave,
                    Sender = Username,
                    Room = CurrentRoom,
                    Timestamp = DateTime.Now
                };
                await SendInternalAsync(leaveMsg, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch
        {
            // Ayrılma bildirimi gönderilemese de bağlantıyı temizle.
        }

        CleanupConnection(reason);

        if (_receiveTask is not null)
        {
            try
            {
                await _receiveTask.ConfigureAwait(false);
            }
            catch
            {
                // İptal veya kapanma.
            }
        }
    }

    private async Task SendInternalAsync(ChatMessage message, CancellationToken ct)
    {
        if (_writer is null)
            throw new InvalidOperationException("Bağlantı akışı hazır değil.");

        await _sendLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await _writer.WriteLineAsync(message.ToJsonLine().AsMemory(), ct).ConfigureAwait(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private async Task ReceiveLoopAsync(CancellationToken ct)
    {
        string disconnectReason = "Sunucu bağlantısı kapandı.";
        try
        {
            while (!ct.IsCancellationRequested && _reader is not null)
            {
                string? line = await _reader.ReadLineAsync(ct).ConfigureAwait(false);
                if (line is null)
                    break;

                ChatMessage? msg;
                try
                {
                    msg = ChatMessage.FromJsonLine(line);
                }
                catch
                {
                    continue;
                }

                if (msg is null)
                    continue;

                if (msg.Type == MessageType.UserList)
                {
                    UserListUpdated?.Invoke(msg.Users ?? []);
                }
                else if (msg.Type == MessageType.Typing)
                {
                    if (!string.Equals(msg.Sender, Username, StringComparison.OrdinalIgnoreCase))
                    {
                        TypingReceived?.Invoke(msg.Sender);
                    }
                }
                else
                {
                    if (msg.Type == MessageType.Error)
                    {
                        ErrorOccurred?.Invoke(msg.Content);
                    }
                    MessageReceived?.Invoke(msg);
                }
            }
        }
        catch (OperationCanceledException)
        {
            disconnectReason = "Bağlantı sonlandırıldı.";
        }
        catch (IOException ex)
        {
            disconnectReason = $"Bağlantı kesildi: {ex.Message}";
        }
        catch (Exception ex)
        {
            disconnectReason = $"Beklenmeyen ağ hatası: {ex.Message}";
            ErrorOccurred?.Invoke(disconnectReason);
        }
        finally
        {
            CleanupConnection(disconnectReason);
        }
    }

    private void CleanupConnection(string reason)
    {
        bool wasInitialized = _tcpClient is not null;
        _cts?.Cancel();
        _reader?.Dispose();
        _writer?.Dispose();
        _tcpClient?.Dispose();

        _reader = null;
        _writer = null;
        _tcpClient = null;
        _cts?.Dispose();
        _cts = null;

        if (wasInitialized)
        {
            Disconnected?.Invoke(reason);
        }
    }

    public void Dispose()
    {
        CleanupConnection("Uygulama kapatıldı.");
        _sendLock.Dispose();
    }
}
