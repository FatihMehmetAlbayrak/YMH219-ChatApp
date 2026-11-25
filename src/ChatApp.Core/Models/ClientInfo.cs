namespace ChatApp.Core.Models;

/// <summary>
/// Sunucuya bağlanan bir istemcinin temel bilgilerini tutar.
/// </summary>
public sealed class ClientInfo
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N")[..8];
    public string Username { get; set; } = string.Empty;
    public string Room { get; set; } = "Genel";
    public string RemoteEndPoint { get; init; } = string.Empty;
    public DateTime ConnectedAt { get; init; } = DateTime.Now;
}
