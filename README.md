# YMH219-ChatApp — İstemci-Sunucu Chat Uygulaması

**Nesne Tabanlı Programlama (YMH 219)** dersi kapsamında C# / .NET ve Windows Forms kullanılarak geliştirilmiş, TCP/IP tabanlı asenkron istemci-sunucu sohbet uygulamasıdır.

---

## Kullanılan Teknoloji ve Kütüphaneler

- **Dil & Platform:** C# 12 / .NET 8 (`net8.0` ve `net8.0-windows`)
- **Arayüz:** Windows Forms (WinForms)
- **Ağ İletişimi:** `System.Net.Sockets` (`TcpListener`, `TcpClient`, `NetworkStream`), `StreamReader` / `StreamWriter`
- **Serileştirme:** `System.Text.Json` (satır bazlı JSON protokolü)
- **Asenkron Programlama:** `async` / `await`, `CancellationTokenSource`, `SemaphoreSlim`, `ConcurrentDictionary`
- **Harici NuGet Paketi:** Gerektirmez (tamamen standart .NET kütüphaneleri ile geliştirilmiştir).

---

## Kurulum ve Çalıştırma Adımları

### 1. Projeyi Klonlama
```bash
git clone https://github.com/fatih-mhmt1702/YMH219-ChatApp.git
cd YMH219-ChatApp
```

### 2. Visual Studio ile Çalıştırma
1. `YMH219.ChatApp.sln` dosyasını Visual Studio ile açın.
2. Çözümü derleyin (`Ctrl + Shift + B`).
3. Önce `ChatApp.Server` projesini başlatın ve **Sunucuyu Başlat** butonuna tıklayın.
4. Ardından bir veya birden fazla `ChatApp.Client` örneği başlatıp kullanıcı adı ve sunucu IP/Port bilgisi ile **Bağlan** butonuna tıklayın.

### 3. Komut Satırı (.NET CLI) ile Çalıştırma
```bash
# Çözümü derle
dotnet build YMH219.ChatApp.sln

# Testleri çalıştır
dotnet run --project tests/ChatApp.Tests/ChatApp.Tests.csproj

# Sunucuyu başlat
dotnet run --project src/ChatApp.Server/ChatApp.Server.csproj

# İstemciyi başlat (yeni terminalde, birden fazla kez çalıştırılabilir)
dotnet run --project src/ChatApp.Client/ChatApp.Client.csproj
```

---

## Uygulamanın Temel Özellikleri

### Asgari Gereksinimler
- **Aynı Bilgisayar veya Yerel Ağ (LAN) Desteği:** Sunucu `0.0.0.0` (tüm ağ arayüzleri) veya `127.0.0.1` üzerinde dinleme yapabilir ve yerel IP adresini arayüzde gösterir.
- **Kullanıcı Adı ile Bağlanma:** İstemciler benzersiz kullanıcı adlarıyla bağlanır; aynı kullanıcı adı kullanımda ise sunucu bağlantıyı güvenli biçimde reddeder.
- **Zaman Damgalı Mesajlar:** Tüm sistem bildirimleri, oda mesajları ve özel mesajlar `[HH:mm:ss]` formatında zaman bilgisiyle gösterilir.
- **Bağlan / Mesaj Gönder / Bağlantıyı Kes:** İstemci arayüzünde tam bağlantı yaşam döngüsü kontrolleri bulunur.
- **Hata Yönetimi:** Bağlantı reddi, sunucu kapanması veya ağ kesintileri uygulamayı çökertmeden kullanıcıya anlaşılır mesajlarla bildirilir.
- **Sunucu İstemci Listesi:** Sunucu tarafında bağlı tüm istemcilerin kullanıcı adı, bulunduğu oda, `IP:Port` ve bağlantı zamanı canlı olarak listelenir.

### İsteğe Bağlı Geliştirmeler
- **Çoklu İstemci ve Oda Sistemi:** Birden fazla istemci aynı anda bağlanabilir; `Genel`, `Yazılım`, `Sohbet`, `Ödev` gibi odalara katılıp anlık oda değiştirebilir.
- **Özel Mesaj (Private Message):** Sağ paneldeki kullanıcı listesinden hedef kişi seçilerek veya `/pm <kullanici> <mesaj>` komutuyla birebir özel mesaj gönderilebilir.
- **Mesaj Geçmişi ve Log Kaydetme:** Hem istemci sohbet geçmişi hem de sunucu olay/mesaj günlükleri `.txt` dosyası olarak dışa aktarılabilir.
- **Sistem Duyurusu:** Sunucu arayüzünden tüm bağlı istemcilere anlık sistem duyurusu gönderilebilir.

---

## Ekran Görüntüleri

### Sunucu Uygulaması (`ChatApp.Server`)
![Sunucu Arayüzü](screenshots/server-ui.png)

### İstemci Uygulaması (`ChatApp.Client`)
![İstemci Arayüzü](screenshots/client-ui.png)

---

## Bilinen Sınırlamalar / Geliştirme Notları

- İletişim şifresiz düz TCP üzerinden JSON satırları ile sağlanmaktadır; üretim ortamları için TLS (`SslStream`) eklenebilir.
- Mesaj geçmişi bellek içi `RichTextBox` üzerinde tutulmaktadır; uygulama kapatıldığında kullanıcı isterse `.txt` olarak kaydedebilir.
- Proje `ChatApp.Core` (iş mantığı ve ağ motoru), `ChatApp.Server` (WinForms sunucu), `ChatApp.Client` (WinForms istemci) ve `ChatApp.Tests` (entegrasyon testleri) katmanlarına ayrılmıştır.

---

## Öğrenci Bilgileri

- **Adı Soyadı:** Fatih Albayrak
- **Öğrenci Numarası:** `[Öğrenci Numaranızı Ekleyin]`
- **Ders:** Nesne Tabanlı Programlama (YMH 219)
