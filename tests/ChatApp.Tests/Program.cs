using System.Net;
using ChatApp.Core.Models;
using ChatApp.Core.Networking;

namespace ChatApp.Tests;

internal static class Program
{
    private static async Task<int> Main()
    {
        var tests = new List<(string Name, Func<Task> Run)>
        {
            ("ChatMessage JSON serileştirme ve biçimlendirme", TestMessageSerializationAsync),
            ("Sunucu ve iki istemci oda mesajlaşması", TestRoomBroadcastAsync),
            ("Özel mesaj (Private Message) iletimi", TestPrivateMessageAsync),
            ("Aynı kullanıcı adı ile bağlanma reddi", TestDuplicateUsernameRejectionAsync),
            ("Oda değiştirme ve kullanıcı listesi güncellemesi", TestRoomChangeAsync)
        };

        int passed = 0;
        foreach ((string name, Func<Task> run) in tests)
        {
            try
            {
                await run();
                Console.WriteLine($"[PASS] {name}");
                passed++;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[FAIL] {name}: {ex.Message}");
            }
        }

        Console.WriteLine($"\nSonuç: {passed}/{tests.Count} test başarılı.");
        return passed == tests.Count ? 0 : 1;
    }

    private static Task TestMessageSerializationAsync()
    {
        var original = new ChatMessage
        {
            Type = MessageType.Chat,
            Sender = "Fatih",
            Room = "Yazılım",
            Content = "Merhaba dünya!",
            Timestamp = new DateTime(2026, 11, 25, 10, 30, 0)
        };

        string json = original.ToJsonLine();
        ChatMessage? parsed = ChatMessage.FromJsonLine(json);
        AssertTrue(parsed is not null, "JSON parse edilemedi.");
        AssertTrue(parsed!.Sender == "Fatih", "Sender eşleşmedi.");
        AssertTrue(parsed.Room == "Yazılım", "Room eşleşmedi.");
        AssertTrue(parsed.Content == "Merhaba dünya!", "Content eşleşmedi.");
        AssertTrue(parsed.FormatForDisplay().Contains("[10:30:00] Fatih: Merhaba dünya!"), "Display formatı hatalı.");
        return Task.CompletedTask;
    }

    private static async Task TestRoomBroadcastAsync()
    {
        using var server = new ChatServerEngine();
        server.Start(IPAddress.Loopback, 0);

        using var client1 = new ChatClientEngine();
        using var client2 = new ChatClientEngine();

        var c2Received = new TaskCompletionSource<ChatMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        client2.MessageReceived += msg =>
        {
            if (msg.Type == MessageType.Chat && msg.Sender == "Ali")
                c2Received.TrySetResult(msg);
        };

        await client1.ConnectAsync("127.0.0.1", server.Port, "Ali", "Genel");
        await client2.ConnectAsync("127.0.0.1", server.Port, "Ayse", "Genel");
        await Task.Delay(150);

        await client1.SendChatMessageAsync("Selam Ayşe!");
        ChatMessage received = await c2Received.Task.WaitAsync(TimeSpan.FromSeconds(3));
        AssertTrue(received.Content == "Selam Ayşe!", "Oda mesajı alınamadı.");

        await client1.DisconnectAsync();
        await client2.DisconnectAsync();
        await server.StopAsync();
    }

    private static async Task TestPrivateMessageAsync()
    {
        using var server = new ChatServerEngine();
        server.Start(IPAddress.Loopback, 0);

        using var ali = new ChatClientEngine();
        using var ayse = new ChatClientEngine();
        using var mehmet = new ChatClientEngine();

        var aysePm = new TaskCompletionSource<ChatMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        bool mehmetSawPm = false;

        ayse.MessageReceived += msg =>
        {
            if (msg.Type == MessageType.Private)
                aysePm.TrySetResult(msg);
        };
        mehmet.MessageReceived += msg =>
        {
            if (msg.Type == MessageType.Private)
                mehmetSawPm = true;
        };

        await ali.ConnectAsync("127.0.0.1", server.Port, "Ali", "Genel");
        await ayse.ConnectAsync("127.0.0.1", server.Port, "Ayse", "Genel");
        await mehmet.ConnectAsync("127.0.0.1", server.Port, "Mehmet", "Genel");
        await Task.Delay(150);

        await ali.SendPrivateMessageAsync("Ayse", "Gizli mesaj");
        ChatMessage pm = await aysePm.Task.WaitAsync(TimeSpan.FromSeconds(3));
        await Task.Delay(150);

        AssertTrue(pm.Content == "Gizli mesaj", "Özel mesaj içeriği uyuşmuyor.");
        AssertTrue(!mehmetSawPm, "Özel mesaj üçüncü kişiye gitmemeli.");

        await ali.DisconnectAsync();
        await ayse.DisconnectAsync();
        await mehmet.DisconnectAsync();
        await server.StopAsync();
    }

    private static async Task TestDuplicateUsernameRejectionAsync()
    {
        using var server = new ChatServerEngine();
        server.Start(IPAddress.Loopback, 0);

        using var c1 = new ChatClientEngine();
        using var c2 = new ChatClientEngine();

        var errorTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        c2.ErrorOccurred += err => errorTcs.TrySetResult(err);

        await c1.ConnectAsync("127.0.0.1", server.Port, "Fatih", "Genel");
        await Task.Delay(100);
        await c2.ConnectAsync("127.0.0.1", server.Port, "Fatih", "Genel");

        string error = await errorTcs.Task.WaitAsync(TimeSpan.FromSeconds(3));
        AssertTrue(error.Contains("zaten kullanımda"), "Tekrarlı kullanıcı adı hatası bekleniyordu.");

        await c1.DisconnectAsync();
        await server.StopAsync();
    }

    private static async Task TestRoomChangeAsync()
    {
        using var server = new ChatServerEngine();
        server.Start(IPAddress.Loopback, 0);

        using var c1 = new ChatClientEngine();
        await c1.ConnectAsync("127.0.0.1", server.Port, "Zeynep", "Genel");
        await Task.Delay(100);
        await c1.ChangeRoomAsync("Yazılım");
        await Task.Delay(150);

        ClientInfo? info = server.ConnectedClients.FirstOrDefault(c => c.Username == "Zeynep");
        AssertTrue(info is not null && info.Room == "Yazılım", "Oda değişikliği sunucuda güncellenmedi.");

        await c1.DisconnectAsync();
        await server.StopAsync();
    }

    private static void AssertTrue(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
