# 🛡️ JsonSafeReader

> **Fast, memory-conscious and resilient JSON reader for .NET — built on top of `System.Text.Json`, with zero third-party dependencies.**

`JsonSafeReader`, büyük JSON dokümanlarından yalnızca ihtiyaç duyulan bölümleri **tam JSON dokümanını komple deserialize etmeden** okuyabilmek için geliştirilmiş, `System.Text.Json` tabanlı hafif bir JSON okuma yardımcı kütüphanesidir.

Özellikle:

- 🚀 yüksek performanslı JSON okuma
- 🧠 düşük bellek tüketimi
- 🌊 `Stream` üzerinden chunk-based streaming
- 🎯 yalnızca belirli JSON property'lerini okuma
- ⛔ belirli property'leri atlama
- 🔄 doğrudan hedef tipe deserialize etme
- 🛡️ geçersiz UTF-8 byte'larına tolerans
- 📦 UTF-8 BOM desteği
- ♻️ `ArrayPool<byte>` kullanımı
- 🔒 kontrollü maksimum buffer boyutu
- 💬 JSON comment desteği
- ➕ trailing comma desteği
- 🧪 bağımlılıksız smoke test altyapısı

gibi özellikleri tek bir API altında birleştirir.

---

## ✨ Neden JsonSafeReader?

Standart JSON deserialize yaklaşımında çoğu zaman bütün JSON dokümanı işlenir:

```text
JSON File
   │
   ▼
Read Entire Document
   │
   ▼
Parse Entire JSON
   │
   ▼
Deserialize Object
   │
   ▼
Use Required Property
```

Ancak büyük JSON dosyalarında uygulamanın ihtiyacı bazen dokümanın tamamı değildir.

Örneğin:

```json
{
    "metadata": { ... },
    "customer": { ... },
    "orders": [ ... ],
    "logs": [ ... ],
    "audit": { ... },
    "attachments": [ ... ]
}
```

Uygulamanın yalnızca:

```text
customer
```

alanına ihtiyacı varsa, diğer milyonlarca byte'lık veriyi gereksiz yere parse etmek ve bellekte tutmak istemeyebilirsiniz.

JsonSafeReader bu problemi şu yaklaşımla çözer:

```text
JSON Stream
    │
    ▼
Utf8JsonReader
    │
    ├── metadata → Skip
    ├── orders   → Skip
    ├── logs     → Skip
    ├── audit    → Skip
    │
    └── customer → Deserialize / Extract
```

Böylece özellikle büyük JSON kaynaklarında **hedef veriye odaklanan okuma** yapılabilir.

---


# 🧭 Tasarım Felsefesi

JsonSafeReader'ın temel tasarım yaklaşımı şu prensiplere dayanır:

### 1. Parse etmek zorunda olmadığın şeyi parse etme

```text
Target-driven parsing
```

### 2. Büyük veriyi gereksiz yere belleğe alma

```text
Streaming
```

### 3. Buffer allocation'larını azalt

```text
ArrayPool
stackalloc
```

### 4. Chunk sınırlarında state kaybetme

```text
JsonReaderState
BytesConsumed
```

### 5. Güvenlik için sınırsız büyüme kullanma

```text
maxBufferSize
```

### 6. Bozuk encoding'i sessizce saklama

```text
Tracking DecoderFallback
Trace warning
```

### 7. Üçüncü parti bağımlılık ekleme

```text
System.Text.Json
```

---

# 🆚 Geleneksel Yaklaşım ile Karşılaştırma

| Özellik | Geleneksel Deserialize | JsonSafeReader |
|---|---:|---:|
| Tüm JSON'u parse etme | Genellikle | Gerekmeyebilir |
| Target property | Sonradan erişim | Doğrudan aranabilir |
| Stream desteği | Senaryoya bağlı | ✅ |
| Chunk parsing | ❌ | ✅ |
| `JsonReaderState` | ❌ | ✅ |
| `ArrayPool` | Genellikle yok | ✅ |
| `stackalloc` optimizasyonu | Genellikle yok | ✅ |
| Property skip | Sınırlı | ✅ |
| Direct `Deserialize<T>` | — | ✅ |
| max buffer limit | Genellikle yok | ✅ |
| Invalid UTF-8 telemetry | Genellikle yok | ✅ |
| BOM handling | Duruma bağlı | ✅ |
| Third-party dependency | — | ❌ |

---

# 🚀 Öne Çıkan Özellikler

| Özellik | JsonSafeReader |
|---|:---:|
| `System.Text.Json` tabanlı | ✅ |
| Üçüncü parti bağımlılık | ❌ |
| String JSON okuma | ✅ |
| Byte JSON okuma | ✅ |
| Stream JSON okuma | ✅ |
| Async Stream okuma | ✅ |
| Dosyadan bölüm okuma | ✅ |
| Belirli property seçme | ✅ |
| Property exclusion | ✅ |
| Doğrudan generic deserialization | ✅ |
| `ArrayPool<byte>` | ✅ |
| Küçük input için stack allocation | ✅ |
| Chunk-based parsing | ✅ |
| `JsonReaderState` devamlılığı | ✅ |
| Chunk boundary güvenliği | ✅ |
| UTF-8 BOM | ✅ |
| Geçersiz UTF-8 toleransı | ✅ |
| Geçersiz UTF-8 telemetry | ✅ |
| Trailing comma | ✅ |
| JSON comment | ✅ |
| Case-insensitive property matching | ✅ |
| `maxBufferSize` sınırı | ✅ |
| Büyük token koruması | ✅ |
| Senkron API | ✅ |
| Asenkron API | ✅ |
| Bağımlılıksız smoke test | ✅ |

---

# 🏗️ Mimari

JsonSafeReader doğrudan .NET'in düşük seviyeli JSON API'lerini kullanır.

Temel yapı:

```text
                    ┌─────────────────────┐
                    │     JsonSafeReader  │
                    └──────────┬──────────┘
                               │
              ┌────────────────┼────────────────┐
              │                │                │
              ▼                ▼                ▼
        String Input      Byte Input       Stream Input
              │                │                │
              └────────────────┼────────────────┘
                               ▼
                       Utf8JsonReader
                               │
                    ┌──────────┴──────────┐
                    │                     │
                    ▼                     ▼
             Property Filter        Exclude Filter
                    │                     │
                    └──────────┬──────────┘
                               ▼
                     Target JSON Element
                               │
                    ┌──────────┴──────────┐
                    │                     │
                    ▼                     ▼
             JsonDocument          Direct Deserialize
```

Kütüphanenin namespace'i:

```csharp
DSO.Core.JsonSafeReader
```

Ana sınıf:

```csharp
JsonSafeReader
```

---

# ⚡ System.Text.Json Üzerine Kurulu

JsonSafeReader kendi JSON parser'ını yeniden icat etmez.

.NET'in yüksek performanslı:

```csharp
Utf8JsonReader
```

API'sini temel parser olarak kullanır.

Bu önemli bir avantajdır.

Çünkü:

- UTF-8 JSON parsing optimize edilmiştir.
- `Span<byte>` desteklenir.
- streaming senaryoları desteklenir.
- düşük allocation yaklaşımı kullanılabilir.
- JSON token seviyesinde ilerleme yapılabilir.

Tam JSON dokümanını `JsonDocument` haline getirmek yerine birçok senaryoda doğrudan:

```csharp
Utf8JsonReader
```

üzerinden hedef property'ye gidilir.

---

# 🎯 Target Property Okuma

En temel özelliklerden biri yalnızca belirli property'yi okumaktır.

Örneğin:

```json
{
    "customer": {
        "Id": 101,
        "Name": "Ayşe Yılmaz"
    },
    "order": {
        "OrderId": 5001,
        "Total": 199.90
    }
}
```

Sadece:

```text
customer
```

alanını okumak:

```csharp
JsonElement? customer =
    JsonSafeReader.ReadJsonFromString(
        json,
        new[] { "customer" });
```

Bu yaklaşım sayesinde dokümanın tamamını application-level object graph haline getirmek zorunda kalmazsınız.

---

# 🎯 Birden Fazla Target Property

Target listesi birden fazla property içerebilir:

```csharp
new[]
{
    "customer",
    "order",
    "invoice"
}
```

Reader JSON içerisindeki property'leri tarayarak ilk uygun hedefi bulduğunda ilgili değeri işler.

Property karşılaştırmaları case-insensitive olarak yapılır.

Örneğin:

```text
customer
Customer
CUSTOMER
```

aynı hedef olarak değerlendirilebilir.

---

# ⛔ Property Exclusion

Bazı alanları özellikle atlamak istediğiniz durumlarda exclusion desteği kullanılabilir.

Örneğin:

```csharp
JsonSafeReader.ReadJsonFromString(
    json,
    Array.Empty<string>(),
    "customer",
    "order");
```

Bu durumda belirtilen property'ler:

```csharp
reader.Skip();
```

ile geçilir.

Bu özellik özellikle büyük JSON dokümanlarında gereksiz alt ağaçların işlenmesini azaltmak için kullanışlıdır.

---

# 🚀 Doğrudan Generic Deserialization

JsonSafeReader'ın en önemli performans özelliklerinden biri hedef JSON değerini önce `JsonDocument` haline getirip sonra deserialize etmek yerine doğrudan:

```csharp
JsonSerializer.Deserialize<T>(
    ref reader,
    options);
```

kullanabilmesidir.

Örneğin:

```csharp
TestCustomer? customer =
    JsonSafeReader.DeserializeFromString<TestCustomer>(
        json,
        new[] { "customer" });
```

Akış:

```text
JSON
 │
 ▼
Utf8JsonReader
 │
 ▼
Find "customer"
 │
 ▼
JsonSerializer.Deserialize<T>(ref reader)
 │
 ▼
T
```

Böylece aradaki gereksiz:

```text
JSON → JsonDocument → JsonElement → GetRawText() → Deserialize
```

zinciri önlenebilir.

---

# 🌊 Streaming JSON

Büyük JSON verilerinde en önemli özelliklerden biri stream desteğidir.

```csharp
await JsonSafeReader.ReadJsonFromStreamAsync(
    stream,
    new[] { "customer" });
```

ve doğrudan tipe deserialize:

```csharp
TestCustomer? customer =
    await JsonSafeReader.DeserializeFromStreamAsync<TestCustomer>(
        stream,
        new[] { "customer" });
```

Bu API'ler özellikle:

- büyük dosyalar
- HTTP response stream'leri
- network stream'leri
- database stream'leri
- dosya arşivleri
- büyük API response'ları

gibi senaryolarda kullanılabilir.

---

# 🧩 Chunk-Based Streaming

Streaming parser tek seferde bütün stream'i belleğe almak yerine parçalar halinde okur.

Temel yapı:

```text
Stream
  │
  ▼
4096 byte
  │
  ▼
Utf8JsonReader
  │
  ▼
JsonReaderState
  │
  ▼
Next 4096 byte
  │
  ▼
Utf8JsonReader
  │
  ▼
Continue
```

Başlangıç buffer boyutu:

```text
4096 bytes
```

olarak kullanılır.

---

# 🧠 JsonReaderState ile Kesintisiz Parsing

Chunk'lar arasında JSON parser state kaybedilmez.

Reader state:

```csharp
JsonReaderState
```

ile korunur.

Bu özellikle bir JSON token'ının chunk sınırında bölünmesi durumunda kritik öneme sahiptir.

Örneğin:

```text
Chunk 1

{
    "customer": {
        "Na
```

ve:

```text
Chunk 2

me": "Ayşe"
    }
}
```

Reader ikinci chunk geldiğinde önceki parser state'i kullanarak JSON'u devam ettirir.

---

# 🛡️ Kritik Chunk Boundary Düzeltmesi

Kütüphanenin önemli güvenilirlik özelliklerinden biri chunk sınırlarında tüketilmemiş byte'ların kaybolmasını önlemesidir.

Önceki yaklaşımda buffer'ın yeniden doldurulması sırasında `Utf8JsonReader` tarafından henüz tüketilmemiş byte'ların atılması riski vardı.

Özellikle:

```text
4096 byte
```

sınırına denk gelen property veya value'larda problem oluşabilirdi.

Mevcut implementasyon:

```csharp
reader.BytesConsumed
```

değerini takip eder.

Tüketilmeyen byte'lar:

```csharp
Buffer.BlockCopy(...)
```

ile buffer'ın başına taşınır.

Sonraki stream read işlemi bu byte'ların üzerine yazmak yerine devamına ekleme yapar.

Bu sayede:

```text
Chunk 1
───────────────┐
               │
        partial token
               │
───────────────┘

Chunk 2
───────────────┐
               │
        remaining token
               │
───────────────┘

             ↓

      Complete JSON token
```

şeklinde güvenli parsing yapılır.

Bu davranış ayrıca testlerde özellikle **4096 byte chunk boundary** senaryosuyla doğrulanmaktadır.

---

# 📦 ArrayPool<byte> Kullanımı

Büyük JSON verilerinde sürekli:

```csharp
new byte[]
```

oluşturmak GC baskısını artırabilir.

JsonSafeReader streaming API'lerinde:

```csharp
ArrayPool<byte>.Shared
```

kullanır.

Temel yaklaşım:

```text
Rent
  │
  ▼
Use
  │
  ▼
Process
  │
  ▼
Return
```

İşlem tamamlandığında buffer tekrar pool'a iade edilir.

Bu özellikle:

- yüksek throughput
- çok sayıda JSON request'i
- uzun süre çalışan servisler
- background worker'lar
- API gateway'ler

gibi ortamlarda faydalıdır.

---

# ⚡ Küçük Veriler İçin Stack Allocation

String tabanlı bazı okuma işlemlerinde küçük JSON içerikleri için:

```csharp
stackalloc
```

kullanılır.

1024 byte'a kadar olan UTF-8 dönüşümlerinde stack üzerinde buffer kullanılabilir.

Daha büyük içeriklerde ise:

```csharp
ArrayPool<byte>
```

kullanılır.

Yaklaşım:

```text
Input Size
    │
    ├── <= 1024 bytes
    │       └── stackalloc
    │
    └── > 1024 bytes
            └── ArrayPool<byte>
```

Bu sayede küçük JSON'larda heap allocation azaltılabilir.

---

# 🔒 maxBufferSize Koruması

Streaming sırasında tek bir JSON token'ı buffer'a sığmayabilir.

Örneğin:

```json
{
    "description": "çok ama çok uzun bir string..."
}
```

Bu durumda buffer gerektiğinde büyütülür.

Ancak kontrolsüz büyüme engellenmiştir.

Varsayılan maksimum buffer:

```text
16 MB
```

olarak tanımlıdır.

```csharp
private const int DefaultMaxBufferSize = 16 * 1024 * 1024;
```

İstenirse çağrı sırasında değiştirilebilir:

```csharp
await JsonSafeReader.ReadJsonFromStreamAsync(
    stream,
    new[] { "target" },
    maxBufferSize: 8 * 1024);
```

Limit aşılırsa:

```csharp
JsonException
```

fırlatılır.

Bu mekanizma özellikle kontrolsüz memory growth riskini azaltır.

---

# 🧱 Dinamik Buffer Growth

Buffer başlangıçta:

```text
4096 bytes
```

olarak kiralanır.

Token sığmazsa kapasite kademeli olarak artırılır:

```text
4 KB
 ↓
8 KB
 ↓
16 KB
 ↓
32 KB
 ↓
...
 ↓
maxBufferSize
```

Her büyütmede mevcut veri yeni buffer'a taşınır.

Maksimum sınıra ulaşıldığında parsing devam ettirilmez.

---

# 🛡️ Güvenli UTF-8 Okuma

JsonSafeReader'ın dikkat çekici özelliklerinden biri geçersiz UTF-8 byte dizilerini tamamen kontrolsüz şekilde bırakmamasıdır.

Örneğin input içerisinde:

```text
0xFF
0xFE
```

gibi geçersiz UTF-8 byte dizileri bulunabilir.

Kütüphane özel bir:

```csharp
DecoderFallback
```

kullanır.

Geçersiz byte dizisi:

```text
Invalid UTF-8
      │
      ▼
Tracking Fallback
      │
      ├── Count++
      │
      ▼
U+FFFD
```

şeklinde işlenir.

---

# 📊 Invalid UTF-8 Telemetry

Buradaki önemli fark, bozuk byte'ın yalnızca değiştirilmesi değildir.

Kütüphane kaç adet geçersiz UTF-8 sequence tespit edildiğini de takip eder.

Ardından:

```csharp
Trace.TraceWarning(...)
```

ile uyarı oluşturur.

Örneğin log seviyesinde:

```text
[JsonSafeReader] source...
X adet geçersiz UTF-8 byte dizisi tespit edildi...
```

şeklinde bilgi elde edilebilir.

Bu yaklaşım:

> "Uygulama çökmeyecek ama veri bozulmuş olabilir."

durumunu görünür hale getirir.

Bu, özellikle dış sistemlerden gelen güvenilmez JSON verileri açısından önemlidir.

---

# 📦 UTF-8 BOM Desteği

JsonSafeReader UTF-8 BOM içeren JSON verilerini de destekler.

Örneğin:

```text
EF BB BF
```

ile başlayan içerikler tespit edilir ve BOM parsing öncesinde temizlenir.

Bu davranış hem string/byte tabanlı okumada hem de dosya okumada dikkate alınmıştır.

Testlerde BOM'lu:

```text
JSON string
```

ve:

```text
UTF-8 BOM'lu dosya
```

senaryoları ayrıca doğrulanmaktadır.

---

# 💬 JSON Comment Desteği

Reader seçeneklerinde:

```csharp
CommentHandling = JsonCommentHandling.Skip
```

kullanılır.

Dolayısıyla JSON içerisinde comment bulunan input'lar tolere edilir.

Örneğin:

```json
{
    // Customer information
    "customer": {
        "Id": 101
    }
}
```

Comment parsing sırasında göz ardı edilir.

---

# ➕ Trailing Comma Desteği

Reader:

```csharp
AllowTrailingCommas = true
```

olarak yapılandırılmıştır.

Örneğin:

```json
{
    "Id": 101,
    "Name": "Test",
}
```

gibi trailing comma içeren JSON'lar desteklenir.

Bu seçenek hem:

```csharp
JsonReaderOptions
```

hem de:

```csharp
JsonDocumentOptions
```

üzerinde uygulanır.

Streaming ve non-streaming yollar arasında davranış tutarlılığı korunur.

---

# ⚙️ Default JsonSerializerOptions

Kütüphanenin varsayılan serializer seçenekleri:

```csharp
JsonSafeReader.DefaultOptions
```

üzerinden erişilebilir.

Varsayılan yapılandırmada:

```text
PropertyNameCaseInsensitive = true
AllowTrailingCommas = true
ReadCommentHandling = Skip
Encoder = UnsafeRelaxedJsonEscaping
IncludeFields = true
```

kullanılır.

Bu sayede kütüphane daha toleranslı JSON kaynaklarıyla çalışmaya uygun hale gelir.

---

# 🔄 Custom JsonSerializerOptions

Varsayılan seçenekler kullanılabileceği gibi çağrı sırasında özel:

```csharp
JsonSerializerOptions
```

verilebilir.

Örneğin:

```csharp
var options = new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true
};
```

Ardından:

```csharp
var customer =
    JsonSafeReader.DeserializeFromString<Customer>(
        json,
        new[] { "customer" },
        options: options);
```

şeklinde kullanılabilir.

---

# 📁 appsettings.json Desteği

JsonSafeReader doğrudan application configuration JSON dosyalarını okuyabilir.

Standart:

```text
appsettings.json
```

dosyasını okumak:

```csharp
JsonElement settings =
    JsonSafeReader.GetAppSetting();
```

Async:

```csharp
JsonElement settings =
    await JsonSafeReader.GetAppSettingAsync();
```

---

# 📁 Özel Configuration Dosyası

Standart `appsettings.json` dışında belirli bir dosya adı da kullanılabilir.

Örneğin:

```text
production.json
```

için:

```csharp
JsonElement settings =
    await JsonSafeReader.GetAppSettingWithFileNameAsync(
        "production");
```

Dosya:

```text
production.json
```

olarak application base directory içerisinden aranır.

---

# 🎯 appsettings Section Okuma

Bütün configuration dokümanını almak yerine belirli bir section alınabilir.

Örneğin:

```json
{
    "Database": {
        "ConnectionString": "...",
        "Timeout": 30
    },
    "Logging": {
        "Level": "Information"
    }
}
```

Sadece:

```text
Database
```

section'ını almak:

```csharp
JsonElement? database =
    JsonSafeReader.ReadSectionFromAppSetting("Database");
```

Async:

```csharp
JsonElement? database =
    await JsonSafeReader.ReadSectionFromAppSettingAsync("Database");
```

---

# 📂 Proje Ayar Dosyası

Application'ın:

```csharp
AppDomain.CurrentDomain.FriendlyName
```

değeri kullanılarak application'a ait:

```text
<ApplicationName>.json
```

dosyası da otomatik olarak bulunabilir.

```csharp
JsonElement settings =
    JsonSafeReader.GetProjectSetting();
```

Belirli section:

```csharp
JsonElement? section =
    JsonSafeReader.ReadSectionFromProjectSetting("Database");
```

---

# 💾 Byte Array Desteği

JSON doğrudan byte array olarak geldiğinde tekrar string'e çevirmek zorunda değilsiniz.

```csharp
byte[] bytes = ...;

JsonElement? result =
    JsonSafeReader.ReadJsonFromBytes(
        bytes,
        new[] { "customer" });
```

Bu özellikle JSON'un zaten byte formatında bulunduğu sistemlerde faydalıdır.

Örneğin:

```text
HTTP
   ↓
byte[]
   ↓
JsonSafeReader
```

şeklinde ekstra:

```text
byte[] → string → byte[]
```

dönüşümleri azaltılabilir.

---

# 🔄 String → UTF-8 → Reader

String tabanlı API'lerde string doğrudan UTF-8 byte'larına çevrilir.

Küçük input:

```text
string
 ↓
UTF-8
 ↓
stackalloc
 ↓
Utf8JsonReader
```

Büyük input:

```text
string
 ↓
UTF-8
 ↓
ArrayPool
 ↓
Utf8JsonReader
```

şeklinde işlenir.

---

# 🧩 JsonElement ile Bağımsız Sonuç

Bölüm okuma API'lerinde bulunan JSON değeri:

```csharp
JsonDocument.ParseValue(ref reader)
```

ile parse edilir ve:

```csharp
doc.RootElement.Clone()
```

ile document ömründen bağımsız hale getirilir.

Bu nedenle dönen:

```csharp
JsonElement
```

ilgili `JsonDocument` dispose edildikten sonra kullanılabilir.

---

# 🧹 Gereksiz JSON Ağaçlarını Parse Etmeme

Exclusion mekanizması sayesinde istenmeyen property'ler:

```csharp
reader.Skip();
```

ile geçilebilir.

Örneğin:

```json
{
    "customer": {...},
    "hugeLogs": [...],
    "attachments": [...],
    "target": {...}
}
```

ve yalnızca:

```text
target
```

gerekiyorsa, `hugeLogs` ve `attachments` gibi alt ağaçların application seviyesinde oluşturulması engellenebilir.

---

# 🧪 Test Edilebilir Tasarım

Projede JsonSafeReader için bağımlılıksız smoke test sınıfı da bulunmaktadır.

Test altyapısı:

```csharp
JsonSafeReaderTests
```

şeklindedir.

Testler xUnit veya NUnit gerektirmez.

Bu yaklaşım özellikle kütüphaneyi küçük ve bağımsız tutmak isteyen projeler için kullanışlıdır.

---

# 🧪 Test Kapsamı

Mevcut testlerde aşağıdaki senaryolar doğrulanmaktadır:

### String Parsing

- `ReadSectionAsElement`
- `ReadJsonFromString`
- target property
- exclude property
- BOM

### Byte Parsing

- `ReadJsonFromBytes`
- UTF-8 byte input
- boş byte array
- null byte array

### Generic Deserialization

- `DeserializeFromString<T>`
- `DeserializeFromBytes<T>`

### Streaming

- `ReadJsonFromStreamAsync`
- `DeserializeFromStreamAsync<T>`

### File Parsing

- dosyadan section okuma
- BOM'lu dosya
- chunk boundary senaryosu

### Encoding

- geçersiz UTF-8 byte
- fallback
- Trace warning

### Error Handling

- `FileNotFoundException`
- `ArgumentException`
- `ArgumentNullException`
- `JsonException`

### Memory Safety

- `maxBufferSize`
- aşırı büyük token

Test dosyası özellikle kritik chunk-boundary, BOM, güvenli encoding ve buffer limit senaryolarını ayrıca kontrol etmektedir.

---

# 🔥 Kritik Chunk Boundary Testi

Test suite içerisinde özellikle:

```text
4096 byte
```

sınırını hedefleyen özel bir test bulunmaktadır.

Test, hedef property'sinin chunk sınırında bölünmesini sağlayarak:

```text
property name
+
property value
```

verisinin iki farklı chunk'a ayrıldığı durumda doğru şekilde okunmasını doğrular.

Test sonucunda:

```text
Id = 777
Name = "Sınır Testi"
```

beklenmektedir.

Bu test, streaming parser'ın gerçek hayatta karşılaşabileceği en kritik edge-case'lerden birisini hedefler.

---

# 🧪 Invalid UTF-8 Testi

Test suite içerisinde kasıtlı olarak:

```text
0xFF
0xFE
```

geçersiz UTF-8 byte'ları JSON içerisine yerleştirilir.

Beklenen davranış:

```text
Exception yok
       ↓
Invalid bytes detect
       ↓
Replacement character
       ↓
JSON parsing devam
       ↓
Trace warning
```

şeklindedir.

Bu davranış testlerde açıkça doğrulanmaktadır.

---

# 🛡️ Hata Yönetimi

JsonSafeReader hataları mümkün olduğunca anlamlı exception'larla bildirir.

Örneğin dosya bulunamazsa:

```csharp
FileNotFoundException
```

oluşturulur ve:

```csharp
FileName
```

property'si gerçek dosya yoluyla doldurulur.

Geçersiz veya boş byte input'larında:

```csharp
ArgumentNullException
```

ve:

```csharp
ArgumentException
```

kullanılır.

Streaming buffer sınırı aşılırsa:

```csharp
JsonException
```

oluşturulur.

---

# 📊 Performans Odaklı Tasarım

JsonSafeReader'ın performans yaklaşımı birkaç katmandan oluşur:

```text
                    Performance
                        │
       ┌────────────────┼────────────────┐
       │                │                │
       ▼                ▼                ▼
 Utf8JsonReader     ArrayPool         Streaming
       │                │                │
       ▼                ▼                ▼
 Low-level         Low allocation     Low memory
 parsing           pressure           footprint
       │
       ▼
 Target-only parsing
       │
       ▼
 Direct Deserialize<T>
```

Özellikle:

```text
Utf8JsonReader
ArrayPool<byte>
stackalloc
JsonReaderState
reader.Skip()
JsonSerializer.Deserialize<T>(ref reader)
```

birlikte kullanılarak gereksiz allocation ve parsing azaltılmaya çalışılmıştır.

---

# 🧠 Memory Efficiency

Kütüphane büyük JSON dokümanlarında özellikle şu yaklaşımı izler:

```text
❌ Entire JSON
       ↓
   Huge object graph

✅ Stream
       ↓
   Chunk
       ↓
   Target
       ↓
   Result
```

Bu nedenle özellikle büyük input'larda bütün JSON'un application memory'sinde tutulması gereken durumları azaltabilir.

> **Not:** Bu, tüm işlemlerin allocation-free olduğu anlamına gelmez. `JsonElement` üretimi veya `JsonSerializer` işlemleri doğal olarak allocation yapabilir. Ama parser seviyesinde gereksiz bütün-document materialization azaltılmaktadır.

---


# 📚 API Referansı

## Project Settings

```csharp
GetProjectSetting()

GetProjectSettingAsync()

ReadSectionFromProjectSetting(string name)

ReadSectionFromProjectSettingAsync(string name)
```

---

## App Settings

```csharp
GetAppSetting()

GetAppSettingAsync()

GetAppSetting(string filePath)

GetAppSettingAsync(string filePath)

GetAppSettingAsync(byte[] jsonBytes)

GetAppSettingWithFileNameAsync(string fileName)

ReadSectionFromAppSetting(string name)

ReadSectionFromAppSettingAsync(string name)
```

---

## Section Reading

```csharp
ReadSectionAsElement(
    string jsonString,
    string targetPropertyName)

ReadSectionAsElementFromFilePath(
    string filePath,
    string targetPropertyName)

ReadSectionAsElementFromFilePathAsync(
    string filePath,
    string targetPropertyName,
    int maxBufferSize = ...)
```

---

## Generic Deserialization

```csharp
DeserializeFromString<T>(
    string jsonString,
    string[] targetElements,
    string[]? excludeElementNames = null,
    JsonSerializerOptions? options = null)
```

```csharp
DeserializeFromBytes<T>(
    byte[] jsonBytes,
    string[] targetElements,
    string[]? excludeElementNames = null,
    JsonSerializerOptions? options = null)
```

```csharp
DeserializeFromStreamAsync<T>(
    Stream stream,
    string[] targetElements,
    string[]? excludeElementNames = null,
    JsonSerializerOptions? options = null,
    int maxBufferSize = ...)
```

---

## JSON Element Reading

```csharp
ReadJsonFromString(
    string jsonString,
    string[] targetElements,
    params string[] excludeElementNames)
```

```csharp
ReadJsonFromBytes(
    ReadOnlySpan<byte> jsonBytes,
    string[] targetElements,
    params string[] excludeElementNames)
```

```csharp
ReadJsonFromStreamAsync(
    Stream stream,
    string[] targetElements,
    string[]? excludeElementNames = null,
    int maxBufferSize = ...)
```

---

# 💻 Kullanım

## 1. String'den Property Okuma

```csharp
string json = """
{
    "customer": {
        "Id": 101,
        "Name": "Ayşe Yılmaz"
    },
    "order": {
        "OrderId": 5001,
        "Total": 199.90
    }
}
""";

JsonElement? customer =
    JsonSafeReader.ReadJsonFromString(
        json,
        new[] { "customer" });
```

---

# 2. JSON'u Doğrudan Tipe Deserialize Etme

```csharp
public class Customer
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
```

```csharp
Customer? customer =
    JsonSafeReader.DeserializeFromString<Customer>(
        json,
        new[] { "customer" });
```

---

# 3. Byte Array'den Okuma

```csharp
byte[] jsonBytes = Encoding.UTF8.GetBytes(json);

JsonElement? customer =
    JsonSafeReader.ReadJsonFromBytes(
        jsonBytes,
        new[] { "customer" });
```

---

# 4. Stream'den Okuma

```csharp
await using FileStream stream =
    File.OpenRead("large-data.json");

JsonElement? customer =
    await JsonSafeReader.ReadJsonFromStreamAsync(
        stream,
        new[] { "customer" });
```

---

# 5. Stream'den Doğrudan Deserialize

```csharp
await using FileStream stream =
    File.OpenRead("large-data.json");

Customer? customer =
    await JsonSafeReader.DeserializeFromStreamAsync<Customer>(
        stream,
        new[] { "customer" });
```

---

# 6. Büyük Token İçin Limit Belirleme

```csharp
JsonElement? result =
    await JsonSafeReader.ReadJsonFromStreamAsync(
        stream,
        new[] { "target" },
        maxBufferSize: 8 * 1024 * 1024);
```

Bu değer, tek bir JSON token'ının buffer'ı kontrolsüz biçimde büyütmesini engeller.

---

# 7. Exclude Kullanımı

```csharp
JsonElement? result =
    JsonSafeReader.ReadJsonFromString(
        json,
        Array.Empty<string>(),
        "logs",
        "attachments",
        "audit");
```

Belirtilen property'ler okunurken `Skip()` edilir.

---

# 8. appsettings.json

```csharp
JsonElement settings =
    JsonSafeReader.GetAppSetting();
```

Belirli section:

```csharp
JsonElement? database =
    JsonSafeReader.ReadSectionFromAppSetting(
        "Database");
```

---

# 🏎️ Hangi Senaryolarda Kullanılmalı?

JsonSafeReader özellikle aşağıdaki durumlarda değerlidir:

### Büyük JSON Dosyaları

```text
100 MB+
500 MB+
1 GB+
```

boyutundaki JSON kaynaklarında yalnızca ihtiyaç duyulan alanların okunması gereken senaryolar.

### Büyük API Response'ları

Bir REST API'nin çok büyük response'undan sadece belirli property'nin alınması.

### Log Processing

Büyük JSON log dosyalarında yalnızca belirli alanların çıkarılması.

### ETL / Data Processing

JSON içerisinden belirli bölümlerin alınarak başka sistemlere aktarılması.

### Background Worker

Uzun süre çalışan servislerde allocation ve memory pressure azaltılması.

### Configuration Processing

`appsettings.json` veya özel JSON configuration dosyalarının section bazlı okunması.

### Network Streaming

Stream olarak gelen JSON verilerinin tamamını belleğe almadan işlenmesi.

---

# 🔐 Güvenlik ve Dayanıklılık

JsonSafeReader'ın "Safe" yaklaşımı yalnızca exception yakalamak değildir.

Birden fazla katmanda kontrol uygulanır:

```text
Input
 │
 ├── Null / Empty validation
 │
 ├── BOM handling
 │
 ├── UTF-8 fallback
 │
 ├── Invalid UTF-8 tracking
 │
 ├── JSON structural validation
 │
 ├── Chunk state preservation
 │
 ├── Buffer limit
 │
 └── Meaningful exceptions
```

Özellikle `maxBufferSize` sınırı, tek bir aşırı büyük token nedeniyle buffer'ın sınırsız şekilde büyümesini engelleyen önemli bir korumadır.

---

# 🧪 Smoke Test Sonuçları

Test suite içerisinde:

```text
String
Bytes
Stream
Async
File
BOM
Chunk Boundary
Invalid UTF-8
Exception Handling
maxBufferSize
DefaultOptions
```

senaryoları kapsanmaktadır.

Test runner toplam başarılı ve başarısız test sayılarını console'a yazacak şekilde tasarlanmıştır.

---

# 🧰 Bağımlılıklar

JsonSafeReader'ın temel JSON işleme altyapısı .NET'in kendi:

```text
System.Text.Json
```

API'lerine dayanır.

Harici JSON parser veya üçüncü parti JSON framework'ü kullanılmaz.

Temel namespace'ler:

```csharp
System.Buffers
System.Diagnostics
System.Text
System.Text.Encodings.Web
System.Text.Json
```

---

# 📦 Kurulum

Kaynak kodu projenize dahil ederek kullanabilirsiniz.

```csharp
using DSO.Core.JsonSafeReader;
```

Ardından:

```csharp
JsonElement? result =
    JsonSafeReader.ReadJsonFromString(
        json,
        new[] { "customer" });
```

---

# 🏁 Özet

`JsonSafeReader`, standart JSON serialization işlemlerini tamamen değiştirmeyi amaçlayan başka bir JSON framework'ü değildir.

Bunun yerine:

> **Büyük veya streaming JSON kaynaklarından yalnızca ihtiyaç duyulan veriyi daha kontrollü, memory-conscious ve resilient bir şekilde okuyabilmek için `System.Text.Json` üzerine inşa edilmiş bir yardımcı katmandır.**

En güçlü tarafları:

```text
🚀 Utf8JsonReader
🌊 Streaming
🧠 Low-memory approach
🎯 Target property parsing
⛔ Exclusion / Skip
⚡ Direct Deserialize<T>
♻️ ArrayPool<byte>
📦 stackalloc
🧩 JsonReaderState
🛡️ Invalid UTF-8 tracking
📄 BOM support
💬 Comment support
➕ Trailing commas
🔒 maxBufferSize
🧪 Critical edge-case tests
❌ Zero third-party dependencies
```

---

# 📌 Özellik Özeti

| Kategori | Özellik |
|---|---|
| Parser | `Utf8JsonReader` |
| JSON Model | `JsonElement` |
| Serialization | `System.Text.Json` |
| Input | String / Bytes / Stream / File |
| Async | ✅ |
| Streaming | ✅ |
| Chunk Parsing | ✅ |
| State Preservation | `JsonReaderState` |
| Memory Pool | `ArrayPool<byte>` |
| Small Buffer Optimization | `stackalloc` |
| Target Filtering | ✅ |
| Exclusion | ✅ |
| Direct Generic Deserialize | ✅ |
| BOM | UTF-8 |
| Invalid UTF-8 | Tolerant + tracked |
| JSON Comments | Skip |
| Trailing Commas | Allowed |
| Case Insensitive | Default |
| Buffer Protection | 16 MB default |
| Custom Buffer Limit | ✅ |
| Configuration | `appsettings.json` |
| Project Settings | `<ApplicationName>.json` |
| Third-party JSON dependency | ❌ |
| Smoke Tests | ✅ |

---

# ⭐ Sonuç

**JsonSafeReader**, özellikle büyük JSON dokümanlarıyla çalışan .NET uygulamalarında:

- gereksiz JSON parsing'i azaltmak,
- stream üzerinden veri işlemek,
- hedef property'lere hızlı şekilde ulaşmak,
- doğrudan generic type'a deserialize etmek,
- allocation baskısını azaltmak,
- chunk boundary problemlerini güvenli şekilde yönetmek,
- bozuk UTF-8 verilerini kontrollü şekilde ele almak,
- büyük token'lar için bellek sınırı uygulamak

için tasarlanmış **hafif ve bağımsız bir JSON reading utility'sidir.**

```text
                JsonSafeReader
                      │
          ┌───────────┼───────────┐
          │           │           │
       Fast        Streaming     Safe
          │           │           │
          ▼           ▼           ▼
    Utf8JsonReader  Chunking   UTF-8 Tracking
    ArrayPool       State      Buffer Limits
    Target Filter   Async      BOM Support
          │           │           │
          └───────────┼───────────┘
                      ▼
              Efficient JSON Access
```

**Built with .NET.  
Powered by `DSO.Core.JsonSafeReader`.  
Designed for large JSON.**