using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using ChatApp.Core.Models;

namespace ChatApp.Core.Networking;

/// <summary>
/// Çoklu istemci, oda ve özel mesaj destekli asenkron TCP sohbet sunucusu motoru.
/// </summary>
public sealed class ChatServerEngine : IDisposable
{
    private sealed class ClientSession : IDisposable
    {
        public ClientInfo Info { get; }
        public TcpClient TcpClient { get; }
        public StreamReader Reader { get; }
        public StreamWriter Writer { get; }
        private readonly SemaphoreSlim _sendLock = new(1, 1);

        public ClientSession(ClientInfo info, TcpClient tcpClient)
        {
            Info = info;
            TcpClient = tcpClient;
            NetworkStream stream = tcpClient.GetStream();
            Reader = new StreamReader(stream, new UTF8Encoding(false), leaveOpen: true);
            Writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
        }

        public async Task SendAsync(ChatMessage message, CancellationToken cancellationToken = default)
        {
            await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await Writer.WriteLineAsync(message.ToJsonLine().AsMemory(), cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _sendLock.Release();
            }
        }

        public void Dispose()
        {
            _sendLock.Dispose();
            Reader.Dispose();
            Writer.Dispose();
            TcpClient.Dispose();
        }
    }

    private readonly ConcurrentDictionary<string, ClientSession> _clients = new();
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptTask;

    public bool IsRunning { get; private set; }
    public int Port { get; private set; }

    public event Action<ClientInfo>? ClientConnected;
    public event Action<ClientInfo>? ClientDisconnected;
    public event Action<ChatMessage>? MessageLogged;
    public event Action<string>? ServerLog;
    public event Action<bool>? ServerStatusChanged;

    public IReadOnlyCollection<ClientInfo> ConnectedClients =>
        _clients.Values.Select(c => c.Info).ToList();

    public void Start(IPAddress bindAddress, int port)
    {
        if (IsRunning)
            throw new InvalidOperationException("Sunucu zaten çalışıyor.");

        if (port is < 0 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(port), "Port 0 ile 65535 arasında olmalıdır.");

        _cts = new CancellationTokenSource();
        _listener = new TcpListener(bindAddress, port);
        _listener.Start();

        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        IsRunning = true;
        ServerStatusChanged?.Invoke(true);
        Log($"Sunucu {bindAddress}:{Port} adresinde başlatıldı.");

        _acceptTask = Task.Run(() => AcceptClientsAsync(_cts.Token));
    }

    public async Task StopAsync()
    {
        if (!IsRunning)
            return;

        IsRunning = false;
        _cts?.Cancel();

        try
        {
            _listener?.Stop();
        }
        catch (SocketException)
        {
            // Dinleyici kapatılırken oluşan soket hatasını yoksay.
        }

        var disconnectNotice = new ChatMessage
        {
            Type = MessageType.System,
            Sender = "Sunucu",
            Content = "Sunucu kapatılıyor. Bağlantı sonlandırıldı.",
            Timestamp = DateTime.Now
        };

        foreach (ClientSession session in _clients.Values.ToList())
        {
            try
            {
                await session.SendAsync(disconnectNotice).ConfigureAwait(false);
            }
            catch
            {
                // İstemci zaten kapanmış olabilir.
            }

            session.Dispose();
        }

        _clients.Clear();

        if (_acceptTask is not null)
        {
            try
            {
                await _acceptTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Normal iptal.
            }
        }

        _cts?.Dispose();
        _cts = null;
        _listener = null;

        ServerStatusChanged?.Invoke(false);
        Log("Sunucu durduruldu.");
    }

    public async Task BroadcastSystemAnnouncementAsync(string content)
    {
        if (!IsRunning || string.IsNullOrWhiteSpace(content))
            return;

        var msg = new ChatMessage
        {
            Type = MessageType.System,
            Sender = "Sunucu",
            Content = $"[Duyuru] {content.Trim()}",
            Timestamp = DateTime.Now
        };

        MessageLogged?.Invoke(msg);
        await BroadcastToAllAsync(msg).ConfigureAwait(false);
    }

    private async Task AcceptClientsAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _listener is not null)
        {
            try
            {
                TcpClient tcpClient = await _listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
                _ = Task.Run(() => HandleClientAsync(tcpClient, ct), ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException ex) when (ct.IsCancellationRequested)
            {
                Log($"Dinleme sonlandırıldı: {ex.Message}");
                break;
            }
            catch (Exception ex)
            {
                Log($"İstemci kabul hatası: {ex.Message}");
            }
        }
    }

    private async Task HandleClientAsync(TcpClient tcpClient, CancellationToken ct)
    {
        string remoteEndPoint = tcpClient.Client.RemoteEndPoint?.ToString() ?? "Bilinmiyor";
        ClientSession? session = null;

        try
        {
            using var tempStream = tcpClient.GetStream();
            using var reader = new StreamReader(tempStream, new UTF8Encoding(false), leaveOpen: true);
            using var writer = new StreamWriter(tempStream, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };

            // İlk mesaj Join olmalıdır.
            string? firstLine = await reader.ReadLineAsync(ct).ConfigureAwait(false);
            ChatMessage? joinMsg = firstLine is not null ? ChatMessage.FromJsonLine(firstLine) : null;

            if (joinMsg is null || joinMsg.Type != MessageType.Join || string.IsNullOrWhiteSpace(joinMsg.Sender))
            {
                var err = new ChatMessage
                {
                    Type = MessageType.Error,
                    Sender = "Sunucu",
                    Content = "Geçersiz bağlantı isteği: Kullanıcı adı gereklidir."
                };
                await writer.WriteLineAsync(err.ToJsonLine().AsMemory(), ct).ConfigureAwait(false);
                tcpClient.Dispose();
                return;
            }

            string requestedUsername = joinMsg.Sender.Trim();
            string requestedRoom = string.IsNullOrWhiteSpace(joinMsg.Room) ? "Genel" : joinMsg.Room.Trim();

            bool duplicate = _clients.Values.Any(c =>
                string.Equals(c.Info.Username, requestedUsername, StringComparison.OrdinalIgnoreCase));

            if (duplicate)
            {
                var err = new ChatMessage
                {
                    Type = MessageType.Error,
                    Sender = "Sunucu",
                    Content = $"'{requestedUsername}' kullanıcı adı zaten kullanımda."
                };
                await writer.WriteLineAsync(err.ToJsonLine().AsMemory(), ct).ConfigureAwait(false);
                tcpClient.Dispose();
                return;
            }

            var info = new ClientInfo
            {
                Username = requestedUsername,
                Room = requestedRoom,
                RemoteEndPoint = remoteEndPoint,
                ConnectedAt = DateTime.Now
            };

            session = new ClientSession(info, tcpClient);
            _clients[info.Id] = session;

            ClientConnected?.Invoke(info);
            Log($"İstemci bağlandı: {info.Username} ({info.RemoteEndPoint}) -> Oda: {info.Room}");

            var welcomeMsg = new ChatMessage
            {
                Type = MessageType.System,
                Sender = "Sunucu",
                Room = info.Room,
                Content = $"{info.Username} '{info.Room}' odasına katıldı.",
                Timestamp = DateTime.Now
            };
            MessageLogged?.Invoke(welcomeMsg);
            await BroadcastToRoomAsync(info.Room, welcomeMsg).ConfigureAwait(false);
            await SendRoomUserListAsync(info.Room).ConfigureAwait(false);

            while (!ct.IsCancellationRequested)
            {
                string? line = await session.Reader.ReadLineAsync(ct).ConfigureAwait(false);
                if (line is null)
                    break;

                ChatMessage? incoming;
                try
                {
                    incoming = ChatMessage.FromJsonLine(line);
                }
                catch
                {
                    continue;
                }

                if (incoming is null)
                    continue;

                await ProcessClientMessageAsync(session, incoming).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Sunucu kapatılıyor.
        }
        catch (IOException)
        {
            // İstemci bağlantıyı kesti.
        }
        catch (Exception ex)
        {
            Log($"İstemci işleme hatası ({remoteEndPoint}): {ex.Message}");
        }
        finally
        {
            if (session is not null && _clients.TryRemove(session.Info.Id, out _))
            {
                string room = session.Info.Room;
                string username = session.Info.Username;
                ClientDisconnected?.Invoke(session.Info);
                Log($"İstemci ayrıldı: {username} ({session.Info.RemoteEndPoint})");

                var leaveMsg = new ChatMessage
                {
                    Type = MessageType.Leave,
                    Sender = "Sunucu",
                    Room = room,
                    Content = $"{username} sohbetten ayrıldı.",
                    Timestamp = DateTime.Now
                };

                MessageLogged?.Invoke(leaveMsg);
                await BroadcastToRoomAsync(room, leaveMsg).ConfigureAwait(false);
                await SendRoomUserListAsync(room).ConfigureAwait(false);
                session.Dispose();
            }
            else
            {
                tcpClient.Dispose();
            }
        }
    }

    private async Task ProcessClientMessageAsync(ClientSession senderSession, ChatMessage msg)
    {
        msg.Sender = senderSession.Info.Username;
        msg.Timestamp = DateTime.Now;

        switch (msg.Type)
        {
            case MessageType.Chat:
                msg.Room = senderSession.Info.Room;
                MessageLogged?.Invoke(msg);
                await BroadcastToRoomAsync(senderSession.Info.Room, msg).ConfigureAwait(false);
                break;

            case MessageType.Private:
                await HandlePrivateMessageAsync(senderSession, msg).ConfigureAwait(false);
                break;

            case MessageType.RoomChange:
                await HandleRoomChangeAsync(senderSession, msg.Room).ConfigureAwait(false);
                break;

            case MessageType.Typing:
                msg.Room = senderSession.Info.Room;
                await BroadcastToRoomExceptAsync(senderSession.Info.Room, senderSession.Info.Id, msg).ConfigureAwait(false);
                break;

            case MessageType.Leave:
                senderSession.TcpClient.Close();
                break;
        }
    }

    private async Task HandlePrivateMessageAsync(ClientSession senderSession, ChatMessage msg)
    {
        string targetName = msg.Recipient.Trim();
        ClientSession? target = _clients.Values.FirstOrDefault(c =>
            string.Equals(c.Info.Username, targetName, StringComparison.OrdinalIgnoreCase));

        if (target is null)
        {
            var err = new ChatMessage
            {
                Type = MessageType.Error,
                Sender = "Sunucu",
                Content = $"'{targetName}' kullanıcısı bulunamadı.",
                Timestamp = DateTime.Now
            };
            await SafeSendAsync(senderSession, err).ConfigureAwait(false);
            return;
        }

        msg.Recipient = target.Info.Username;
        MessageLogged?.Invoke(msg);
        await SafeSendAsync(target, msg).ConfigureAwait(false);
        if (target.Info.Id != senderSession.Info.Id)
        {
            await SafeSendAsync(senderSession, msg).ConfigureAwait(false);
        }
    }

    private async Task HandleRoomChangeAsync(ClientSession session, string newRoomRaw)
    {
        string newRoom = string.IsNullOrWhiteSpace(newRoomRaw) ? "Genel" : newRoomRaw.Trim();
        string oldRoom = session.Info.Room;

        if (string.Equals(oldRoom, newRoom, StringComparison.OrdinalIgnoreCase))
            return;

        session.Info.Room = newRoom;
        ClientConnected?.Invoke(session.Info); // UI'da oda bilgisini güncellemek için

        var leftNotice = new ChatMessage
        {
            Type = MessageType.RoomChange,
            Sender = "Sunucu",
            Room = oldRoom,
            Content = $"{session.Info.Username} '{newRoom}' odasına geçti.",
            Timestamp = DateTime.Now
        };
        await BroadcastToRoomAsync(oldRoom, leftNotice).ConfigureAwait(false);
        await SendRoomUserListAsync(oldRoom).ConfigureAwait(false);

        var joinedNotice = new ChatMessage
        {
            Type = MessageType.RoomChange,
            Sender = "Sunucu",
            Room = newRoom,
            Content = $"{session.Info.Username} '{newRoom}' odasına katıldı.",
            Timestamp = DateTime.Now
        };
        MessageLogged?.Invoke(joinedNotice);
        await BroadcastToRoomAsync(newRoom, joinedNotice).ConfigureAwait(false);
        await SendRoomUserListAsync(newRoom).ConfigureAwait(false);
    }

    private async Task SendRoomUserListAsync(string room)
    {
        List<string> usersInRoom = _clients.Values
            .Where(c => string.Equals(c.Info.Room, room, StringComparison.OrdinalIgnoreCase))
            .Select(c => c.Info.Username)
            .OrderBy(u => u, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var listMsg = new ChatMessage
        {
            Type = MessageType.UserList,
            Sender = "Sunucu",
            Room = room,
            Users = usersInRoom,
            Timestamp = DateTime.Now
        };

        await BroadcastToRoomAsync(room, listMsg).ConfigureAwait(false);
    }

    private Task BroadcastToRoomAsync(string room, ChatMessage message)
    {
        IEnumerable<Task> tasks = _clients.Values
            .Where(c => string.Equals(c.Info.Room, room, StringComparison.OrdinalIgnoreCase))
            .Select(c => SafeSendAsync(c, message));

        return Task.WhenAll(tasks);
    }

    private Task BroadcastToRoomExceptAsync(string room, string excludedClientId, ChatMessage message)
    {
        IEnumerable<Task> tasks = _clients.Values
            .Where(c => c.Info.Id != excludedClientId && string.Equals(c.Info.Room, room, StringComparison.OrdinalIgnoreCase))
            .Select(c => SafeSendAsync(c, message));

        return Task.WhenAll(tasks);
    }

    private Task BroadcastToAllAsync(ChatMessage message)
    {
        IEnumerable<Task> tasks = _clients.Values.Select(c => SafeSendAsync(c, message));
        return Task.WhenAll(tasks);
    }

    private static async Task SafeSendAsync(ClientSession session, ChatMessage message)
    {
        try
        {
            await session.SendAsync(message).ConfigureAwait(false);
        }
        catch
        {
            // Gönderim hatası istemci kopuşu sırasında yakalanır.
        }
    }

    private void Log(string text) => ServerLog?.Invoke($"[{DateTime.Now:HH:mm:ss}] {text}");

    public void Dispose()
    {
        if (IsRunning)
        {
            StopAsync().GetAwaiter().GetResult();
        }
    }
}
