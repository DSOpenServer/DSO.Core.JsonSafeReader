using System.Buffers;
using System.Diagnostics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace DSO.Core.JsonSafeReader
{
    public static class JsonSafeReader
    {
        private static readonly JsonReaderOptions ReaderOptions = new JsonReaderOptions
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip
        };

        private static readonly JsonDocumentOptions DocumentOptions = new JsonDocumentOptions
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip
        };

        // Streaming (chunk tabanlı) okumalarda tek bir token (property adı + değeri aranırken)
        // arabelleğin katlanarak büyüyebileceği azami boyut. Bunun bir üst sınırı olmazsa,
        // çok büyük veya kötü amaçlı bir JSON girdisi kontrolsüz bellek tüketimine yol açabilir.
        private const int DefaultMaxBufferSize = 16 * 1024 * 1024; // 16 MB

        // BOM (Byte Order Mark) kontrolünü tekrar tekrar yazmamak için tek bir yerden yapıyoruz.
        private static ReadOnlySpan<byte> TrimUtf8Bom(ReadOnlySpan<byte> utf8Bytes)
        {
            if (utf8Bytes.Length >= 3 && utf8Bytes[0] == 0xEF && utf8Bytes[1] == 0xBB && utf8Bytes[2] == 0xBF)
            {
                return utf8Bytes[3..];
            }
            return utf8Bytes;
        }

        #region ProjectSetting

        public static JsonElement GetProjectSetting()
        {
            return GetProjectSettingAsync().GetAwaiter().GetResult();
        }

        public static Task<JsonElement> GetProjectSettingAsync()
        {
            return GetAppSettingAsync(Path.Combine(AppContext.BaseDirectory, string.Concat(AppDomain.CurrentDomain.FriendlyName, ".json")));
        }

        public static JsonElement? ReadSectionFromProjectSetting(string name)
        {
            return ReadSectionFromProjectSettingAsync(name).GetAwaiter().GetResult();
        }

        public static Task<JsonElement?> ReadSectionFromProjectSettingAsync(string name)
        {
            return ReadSectionAsElementFromFilePathAsync(Path.Combine(AppContext.BaseDirectory, string.Concat(AppDomain.CurrentDomain.FriendlyName, ".json")), name);
        }

        #endregion

        #region GetAppSetting
        public static JsonElement GetAppSetting()
        {
            return GetAppSettingAsync().GetAwaiter().GetResult();
        }

        public static Task<JsonElement> GetAppSettingAsync()
        {
            return GetAppSettingAsync(Path.Combine(AppContext.BaseDirectory, "appsettings.json"));
        }

        public static JsonElement? ReadSectionFromAppSetting(string name)
        {
            return ReadSectionFromAppSettingAsync(name).GetAwaiter().GetResult();
        }

        public static Task<JsonElement?> ReadSectionFromAppSettingAsync(string name)
        {
            return ReadSectionAsElementFromFilePathAsync(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), name);
        }

        public static Task<JsonElement> GetAppSettingWithFileNameAsync(string fileName)
        {
            return GetAppSettingAsync(Path.Combine(AppContext.BaseDirectory, string.Concat(fileName, ".json")));
        }

        public static JsonElement GetAppSetting(string filePath)
        {
            return GetAppSettingAsync(filePath).GetAwaiter().GetResult();
        }

        public static async Task<JsonElement> GetAppSettingAsync(string filePath)
        {
            if (!File.Exists(filePath)) throw new FileNotFoundException($"Ayar dosyası bulunamadı: {filePath}", filePath);

            // NOT: Sayaç (fallback) her çağrıda ayrı olmalı; bu yüzden burada statik SafeEncoding
            // DEĞİL, izleme yapabilen taze bir encoding örneği kullanılıyor (bkz. CreateTrackingSafeEncoding).
            var (encoding, fallback) = CreateTrackingSafeEncoding();
            using var streamReader = new StreamReader(filePath, encoding, detectEncodingFromByteOrderMarks: true);
            return await ProcessAndLoadWithSafeEncodingAsync(streamReader, filePath, fallback).ConfigureAwait(false);
        }

        public static async Task<JsonElement> GetAppSettingAsync(byte[] jsonBytes)
        {
            if (jsonBytes == null) throw new ArgumentNullException(nameof(jsonBytes));
            if (jsonBytes.Length == 0) throw new ArgumentException("Boş byte dizisi geçerli bir JSON içeriği değildir.", nameof(jsonBytes));

            var (encoding, fallback) = CreateTrackingSafeEncoding();
            using var memoryStream = new MemoryStream(jsonBytes);
            using var streamReader = new StreamReader(memoryStream, encoding, detectEncodingFromByteOrderMarks: true);
            return await ProcessAndLoadWithSafeEncodingAsync(streamReader, "<byte[]>", fallback).ConfigureAwait(false);
        }

        // Her çağrı için taze bir fallback sayacı üretir (thread-safety: sayaç paylaşılamaz).
        // UTF8Encoding örneğinin kendisi ucuzdur; asıl maliyet I/O'dadır, bu yüzden statik
        // SafeEncoding'in "hafıza dostu" kazancından burada bilinçli olarak vazgeçiliyor.
        private static (Encoding Encoding, InvalidByteTrackingFallback Fallback) CreateTrackingSafeEncoding()
        {
            var fallback = new InvalidByteTrackingFallback();
            var encoding = Encoding.GetEncoding(
                "utf-8",
                new EncoderReplacementFallback(" "),
                fallback);
            return (encoding, fallback);
        }

        private static async Task<JsonElement> ProcessAndLoadWithSafeEncodingAsync(
            StreamReader streamReader,
            string sourceDescription,
            InvalidByteTrackingFallback fallback)
        {
            using var memoryStream = new MemoryStream();

            using (var writer = new StreamWriter(memoryStream, new UTF8Encoding(false), bufferSize: 4096, leaveOpen: true))
            {
                char[] buffer = new char[4096];
                int charsRead;
                while ((charsRead = await streamReader.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
                {
                    await writer.WriteAsync(buffer, 0, charsRead).ConfigureAwait(false);
                }
                await writer.FlushAsync().ConfigureAwait(false);
            }

            // Artık sessiz değil: geçersiz UTF-8 byte dizisi bulunduysa iz bırakılıyor.
            if (fallback.InvalidSequenceCount > 0)
            {
                Trace.TraceWarning(
                    $"[JsonSafeReader] '{sourceDescription}' kaynağında {fallback.InvalidSequenceCount} adet geçersiz UTF-8 byte dizisi tespit edildi ve U+FFFD ile değiştirildi. " +
                    "Dosyanın gerçek kodlaması UTF-8 olmayabilir; veri sessizce bozulmuş olabilir.");
            }

            memoryStream.Position = 0;

            try
            {
                using JsonDocument doc = await JsonDocument.ParseAsync(memoryStream, DocumentOptions).ConfigureAwait(false);
                return doc.RootElement.Clone();
            }
            catch (JsonException ex)
            {
                throw new JsonException($"JSON Tam okuma esnasında kritik bir yapısal hata oluştu: {ex.Message}", ex);
            }
        }

        // Decoder'ın karşılaştığı geçersiz byte dizilerini sayan fallback.
        // DecoderReplacementFallback ile aynı davranışı sergiler (U+FFFD üretir) ama sayaç tutar.
        private sealed class InvalidByteTrackingFallback : DecoderFallback
        {
            public int InvalidSequenceCount;

            public override int MaxCharCount => 1;

            public override DecoderFallbackBuffer CreateFallbackBuffer() => new TrackingBuffer(this);

            private sealed class TrackingBuffer : DecoderFallbackBuffer
            {
                private readonly InvalidByteTrackingFallback _owner;
                private bool _pending;

                public TrackingBuffer(InvalidByteTrackingFallback owner) => _owner = owner;

                public override bool Fallback(byte[] bytesUnknown, int index)
                {
                    _owner.InvalidSequenceCount++;
                    _pending = true;
                    return true;
                }

                public override char GetNextChar()
                {
                    if (!_pending) return '\0';
                    _pending = false;
                    return '\uFFFD';
                }

                public override bool MovePrevious() => false;

                public override int Remaining => _pending ? 1 : 0;
            }
        }

        #endregion

        #region ReadSection
        public static JsonElement? ReadSectionAsElement(string jsonString, string targetPropertyName)
        {
            if (string.IsNullOrEmpty(jsonString) || string.IsNullOrEmpty(targetPropertyName))
            {
                return null;
            }

            ReadOnlySpan<char> charSpan = jsonString.AsSpan();
            int maxByteCount = Encoding.UTF8.GetMaxByteCount(charSpan.Length);

            // Küçük metinlerde Zero Allocation için stackalloc
            // Büyük metinlerde GC yükünü sıfırlamak için ArrayPool
            byte[]? rentedArray = null;
            Span<byte> utf8Bytes = maxByteCount <= 1024
                ? stackalloc byte[maxByteCount]
                : (rentedArray = ArrayPool<byte>.Shared.Rent(maxByteCount));

            JsonReaderState state = new JsonReaderState(ReaderOptions);

            try
            {
                int actualByteCount = Encoding.UTF8.GetBytes(charSpan, utf8Bytes);
                ReadOnlySpan<byte> validUtf8Bytes = TrimUtf8Bom(utf8Bytes[0..actualByteCount]);

                var reader = new Utf8JsonReader(validUtf8Bytes, isFinalBlock: true, state);

                while (reader.Read())
                {
                    if (reader.TokenType == JsonTokenType.PropertyName && reader.ValueTextEquals(targetPropertyName))
                    {
                        if (!reader.Read()) return null;

                        using JsonDocument doc = JsonDocument.ParseValue(ref reader);
                        return doc.RootElement.Clone();
                    }
                }

                return null;
            }
            finally
            {
                if (rentedArray != null)
                {
                    ArrayPool<byte>.Shared.Return(rentedArray);
                }
            }
        }

        public static JsonElement? ReadSectionAsElementFromFilePath(string filePath, string targetPropertyName)
        {
            return ReadSectionAsElementFromFilePathAsync(filePath, targetPropertyName).GetAwaiter().GetResult();
        }

        // DÜZELTME (kritik hata): Orijinal implementasyon her chunk okumasında buffer'ı
        // baştan (offset 0) dolduruyor ve Utf8JsonReader'ın TÜKETMEDİĞİ (unconsumed) byte'ları
        // atıyordu. Hedef property'nin adı ya da değeri tam 4096 byte sınırına denk gelirse
        // (büyük dosyalarda kaçınılmaz), reader'a verilen byte akışı koptuğu için parse ya
        // sessizce yanlış sonuç üretiyor ya da anlamsız hatalar fırlatıyordu.
        //
        // Çözüm: dosyanın sonundaki ReadJsonFromStreamAsync/ProcessBuffer'da zaten doğru
        // uygulanan pattern'i buraya da taşıyoruz -> reader.BytesConsumed takip edilir,
        // tüketilmeyen kuyruk Buffer.BlockCopy ile bir sonraki okumanın başına taşınır.
        // "isTargetFound" bayrağı chunk'lar arasında korunmaya devam ediyor çünkü property
        // adı bir chunk'ta, değeri sonraki chunk'ta bulunabilir.
        public static async Task<JsonElement?> ReadSectionAsElementFromFilePathAsync(
            string filePath,
            string targetPropertyName,
            int maxBufferSize = DefaultMaxBufferSize)
        {
            if (!File.Exists(filePath)) throw new FileNotFoundException($"Ayar dosyası bulunamadı: {filePath}", filePath);

            using FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 4096, useAsync: true);

            byte[] buffer = ArrayPool<byte>.Shared.Rent(4096);
            int bufferCount = 0;
            bool bomChecked = false;
            bool isFinalBlock = false;
            JsonReaderState state = new JsonReaderState(ReaderOptions);
            bool isTargetFound = false;

            try
            {
                while (true)
                {
                    int bytesRead = await fs.ReadAsync(buffer.AsMemory(bufferCount, buffer.Length - bufferCount)).ConfigureAwait(false);
                    if (bytesRead == 0)
                    {
                        isFinalBlock = true;
                        if (bufferCount == 0) break;
                    }
                    bufferCount += bytesRead;

                    if (!bomChecked)
                    {
                        bomChecked = true;
                        if (bufferCount >= 3 && buffer[0] == 0xEF && buffer[1] == 0xBB && buffer[2] == 0xBF)
                        {
                            Buffer.BlockCopy(buffer, 3, buffer, 0, bufferCount - 3);
                            bufferCount -= 3;
                        }
                    }

                    var chunkResult = ProcessSectionChunk(buffer.AsSpan(0, bufferCount), isFinalBlock, state, targetPropertyName, isTargetFound);
                    state = chunkResult.NextState;
                    isTargetFound = chunkResult.TargetFound;

                    if (chunkResult.MatchedElement.HasValue)
                    {
                        return chunkResult.MatchedElement;
                    }

                    int bytesConsumed = (int)chunkResult.BytesConsumed;
                    if (bytesConsumed > 0)
                    {
                        // Tüketilmeyen kuyruğu (varsa) buffer'ın başına taşı; bir sonraki okuma
                        // bu kuyruğun DEVAMINI ekleyecek, üzerine yazmayacak.
                        Buffer.BlockCopy(buffer, bytesConsumed, buffer, 0, bufferCount - bytesConsumed);
                        bufferCount -= bytesConsumed;
                    }
                    else if (bufferCount == buffer.Length)
                    {
                        // Tek bir token (ör. çok uzun bir string değeri) mevcut buffer'a sığmadı.
                        if (buffer.Length >= maxBufferSize)
                        {
                            throw new JsonException(
                                $"'{targetPropertyName}' aranırken tek bir JSON token'ı izin verilen azami arabellek boyutunu ({maxBufferSize:N0} byte) aştı. " +
                                "Çok büyük bir değer olabilir ya da veri hatalı biçimlendirilmiş olabilir.");
                        }

                        int newSize = (int)Math.Min((long)buffer.Length * 2, maxBufferSize);
                        byte[] newBuffer = ArrayPool<byte>.Shared.Rent(newSize);
                        Buffer.BlockCopy(buffer, 0, newBuffer, 0, bufferCount);
                        ArrayPool<byte>.Shared.Return(buffer);
                        buffer = newBuffer;
                    }

                    if (isFinalBlock) break;
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }

            return null;
        }

        private static SectionChunkResult ProcessSectionChunk(
            ReadOnlySpan<byte> bufferSpan,
            bool isFinalBlock,
            JsonReaderState currentState,
            string targetPropertyName,
            bool targetFoundInPreviousChunk)
        {
            var reader = new Utf8JsonReader(bufferSpan, isFinalBlock, currentState);
            bool targetFound = targetFoundInPreviousChunk;

            try
            {
                while (reader.Read())
                {
                    if (!targetFound)
                    {
                        if (reader.TokenType == JsonTokenType.PropertyName && reader.ValueTextEquals(targetPropertyName))
                        {
                            targetFound = true;
                        }
                        continue;
                    }

                    // Değerin byte'ları bu chunk'ta henüz tam gelmediyse bir sonraki chunk'ı bekle
                    if (reader.TokenType == JsonTokenType.None || reader.TokenType == JsonTokenType.PropertyName)
                    {
                        continue;
                    }

                    using JsonDocument doc = JsonDocument.ParseValue(ref reader);
                    return new SectionChunkResult(doc.RootElement.Clone(), reader.BytesConsumed, reader.CurrentState, targetFound);
                }
            }
            catch (JsonException) when (!isFinalBlock)
            {
                // Chunk sınırında token yarım kalmış olabilir; BytesConsumed/state korunarak
                // bir sonraki chunk ile devam edilecek. Son (final) blokta ise hata gerçek
                // bir yapısal bozukluğu gösterir, bu yüzden burada yutulmaz.
            }

            return new SectionChunkResult(null, reader.BytesConsumed, reader.CurrentState, targetFound);
        }

        private readonly struct SectionChunkResult
        {
            public JsonElement? MatchedElement { get; }
            public long BytesConsumed { get; }
            public JsonReaderState NextState { get; }
            public bool TargetFound { get; }

            public SectionChunkResult(JsonElement? matchedElement, long bytesConsumed, JsonReaderState nextState, bool targetFound)
            {
                MatchedElement = matchedElement;
                BytesConsumed = bytesConsumed;
                NextState = nextState;
                TargetFound = targetFound;
            }
        }

        #endregion

        // Madde 6: dışarıdan yeniden atanamasın diye readonly, dışarıdan mutate edilmesin diye
        // property olarak sunuluyor. (.NET 8+ hedefliyorsanız ek güvence için static ctor'da
        // DefaultOptions.MakeReadOnly() çağırabilirsiniz.)
        private static readonly JsonSerializerOptions _defaultOptions = new JsonSerializerOptions
        {
            //NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString,
            PropertyNameCaseInsensitive = true,
            AllowTrailingCommas = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            IncludeFields = true,
        };

        public static JsonSerializerOptions DefaultOptions => _defaultOptions;

        #region JsonDeserialize

        public static T? DeserializeFromString<T>(
            string jsonString,
            string[] targetElements,
            string[]? excludeElementNames = null,
            JsonSerializerOptions? options = null)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(jsonString);

            return DeserializeFromBytes<T>(bytes, targetElements, excludeElementNames, options);
        }

        public static T? DeserializeFromBytes<T>(
            byte[] jsonBytes,
            string[] targetElements,
            string[]? excludeElementNames = null,
            JsonSerializerOptions? options = null)
        {
            if (jsonBytes == null || jsonBytes.Length == 0) return default;

            var validTargets = targetElements?.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var excludeSet = excludeElementNames?.Where(e => !string.IsNullOrWhiteSpace(e)).Select(e => e.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);

            var reader = new Utf8JsonReader(jsonBytes, isFinalBlock: true, state: new JsonReaderState(ReaderOptions));
            bool isTargetEmpty = validTargets == null || validTargets.Count == 0;

            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.PropertyName)
                {
                    string propertyName = reader.GetString()!;

                    if (excludeSet != null && excludeSet.Contains(propertyName))
                    {
                        reader.Skip();
                        continue;
                    }

                    if (isTargetEmpty || validTargets.Contains(propertyName))
                    {
                        if (!reader.Read()) break;

                        // EN PERFORMANSLI NOKTA: JsonDocument oluşturmadan doğrudan Utf8JsonReader üzerinden T türüne deserialize eder
                        return JsonSerializer.Deserialize<T>(ref reader, options ?? DefaultOptions);
                    }
                }
            }

            return default;
        }

        public static async Task<T?> DeserializeFromStreamAsync<T>(
            Stream stream,
            string[] targetElements,
            string[]? excludeElementNames = null,
            JsonSerializerOptions? options = null,
            int maxBufferSize = DefaultMaxBufferSize)
        {
            var validTargets = targetElements?.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var excludeSet = excludeElementNames?.Where(e => !string.IsNullOrWhiteSpace(e)).Select(e => e.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);

            byte[] buffer = ArrayPool<byte>.Shared.Rent(4096);
            int bufferCount = 0;
            // Tutarlılık: ReaderOptions (AllowTrailingCommas / CommentHandling.Skip) burada da uygulanmalı,
            // aksi halde bu metot dosyanın geri kalanından farklı (daha katı) davranır.
            JsonReaderState readerState = new JsonReaderState(ReaderOptions);
            bool isFinalBlock = false;
            T? result = default;

            try
            {
                while (true)
                {
                    int bytesRead = await stream.ReadAsync(buffer.AsMemory(bufferCount, buffer.Length - bufferCount)).ConfigureAwait(false);
                    if (bytesRead == 0)
                    {
                        isFinalBlock = true;
                        if (bufferCount == 0) break;
                    }

                    bufferCount += bytesRead;

                    var processResult = ProcessBuffer<T>(
                        buffer.AsSpan(0, bufferCount),
                        isFinalBlock,
                        readerState,
                        validTargets,
                        excludeSet,
                        options ?? DefaultOptions);

                    readerState = processResult.NextState;

                    if (processResult.IsFound)
                    {
                        result = processResult.Value;
                        break;
                    }

                    int bytesConsumed = (int)processResult.BytesConsumed;
                    if (bytesConsumed > 0)
                    {
                        Buffer.BlockCopy(buffer, bytesConsumed, buffer, 0, bufferCount - bytesConsumed);
                        bufferCount -= bytesConsumed;
                    }
                    else if (bufferCount == buffer.Length)
                    {
                        if (buffer.Length >= maxBufferSize)
                        {
                            throw new JsonException(
                                $"Akıştaki tek bir JSON token'ı izin verilen azami arabellek boyutunu ({maxBufferSize:N0} byte) aştı. " +
                                "Çok büyük bir değer olabilir ya da veri hatalı biçimlendirilmiş olabilir.");
                        }

                        int newSize = (int)Math.Min((long)buffer.Length * 2, maxBufferSize);
                        byte[] newBuffer = ArrayPool<byte>.Shared.Rent(newSize);
                        Buffer.BlockCopy(buffer, 0, newBuffer, 0, bufferCount);
                        ArrayPool<byte>.Shared.Return(buffer);
                        buffer = newBuffer;
                    }

                    if (isFinalBlock) break;
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }

            return result;
        }

        private static ParseResult<T> ProcessBuffer<T>(
            ReadOnlySpan<byte> bufferSpan,
            bool isFinalBlock,
            JsonReaderState currentState,
            HashSet<string> validTargets,
            HashSet<string> excludeSet,
            JsonSerializerOptions options)
        {
            var reader = new Utf8JsonReader(bufferSpan, isFinalBlock, currentState);
            bool isTargetEmpty = validTargets == null || validTargets.Count == 0;

            while (reader.Read())
                if (reader.TokenType == JsonTokenType.PropertyName)
                {
                    string propertyName = reader.GetString()!;

                    if (excludeSet != null && excludeSet.Contains(propertyName))
                    {
                        reader.Skip();
                        continue;
                    }

                    if (isTargetEmpty || validTargets.Contains(propertyName))
                    {
                        if (!reader.Read()) break;

                        // Hedef elementi bulduğumuz an doğrudan hedef tipe deserialize ediyoruz
                        T? value = JsonSerializer.Deserialize<T>(ref reader, options);
                        return new ParseResult<T>(value, true, reader.BytesConsumed, reader.CurrentState);
                    }
                }

            return new ParseResult<T>(default, false, reader.BytesConsumed, reader.CurrentState);
        }


        private readonly struct ParseResult<T>
        {
            public T? Value { get; }
            public bool IsFound { get; }
            public long BytesConsumed { get; }
            public JsonReaderState NextState { get; }

            public ParseResult(T? value, bool isFound, long bytesConsumed, JsonReaderState nextState)
            {
                Value = value;
                IsFound = isFound;
                BytesConsumed = bytesConsumed;
                NextState = nextState;
            }
        }

        #endregion

        public static JsonElement? ReadJsonFromString(
            string jsonString,
            string[] targetElements,
            params string[] excludeElementNames)
        {
            if (string.IsNullOrEmpty(jsonString))
            {
                return null;
            }

            ReadOnlySpan<char> charSpan = jsonString.AsSpan();
            int maxByteCount = Encoding.UTF8.GetMaxByteCount(charSpan.Length);

            // Küçük metinlerde Zero Allocation için stackalloc
            // Büyük metinlerde GC yükünü sıfırlamak için ArrayPool
            byte[]? rentedArray = null;
            Span<byte> utf8Bytes = maxByteCount <= 1024
                ? stackalloc byte[maxByteCount]
                : (rentedArray = ArrayPool<byte>.Shared.Rent(maxByteCount));

            JsonReaderState state = new JsonReaderState(ReaderOptions);

            // NOT: rentedArray != null olduğunda ArrayPool'a iade etmek için try/finally şarttı;
            // orijinal kodda bu eksikti ve büyük (>1024 byte) girdilerde her çağrıda buffer sızıyordu.
            try
            {
                int actualByteCount = Encoding.UTF8.GetBytes(charSpan, utf8Bytes);
                ReadOnlySpan<byte> validUtf8Bytes = TrimUtf8Bom(utf8Bytes[0..actualByteCount]);

                return ReadJsonFromBytes(validUtf8Bytes, targetElements, excludeElementNames);
            }
            finally
            {
                if (rentedArray != null)
                {
                    ArrayPool<byte>.Shared.Return(rentedArray);
                }
            }
        }

        public static JsonElement? ReadJsonFromBytes(
            ReadOnlySpan<byte> jsonBytes,
            string[] targetElements,
            params string[] excludeElementNames)
        {
            if (jsonBytes.IsEmpty) return null;

            // Filtre setlerini hazırlıyoruz
            var validTargets = targetElements?
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var excludeSet = excludeElementNames?
                .Where(e => !string.IsNullOrWhiteSpace(e))
                .Select(e => e.Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            JsonReaderState readerState = new JsonReaderState(ReaderOptions);

            // Doğrudan byte array'i Span olarak tarayıcıya (reader) veriyoruz
            var reader = new Utf8JsonReader(jsonBytes, isFinalBlock: true, state: readerState);
            bool isTargetEmpty = validTargets == null || validTargets.Count == 0;

            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.PropertyName)
                {
                    string propertyName = reader.GetString();

                    // Hariç tutulacak elementleri atla
                    if (excludeSet != null && excludeSet.Contains(propertyName))
                    {
                        reader.Skip();
                        continue;
                    }

                    // Hedef elementi ara
                    if (isTargetEmpty || validTargets.Contains(propertyName))
                    {
                        if (!reader.Read()) break; // Değerin başladığı token'a geç ([ veya { gibi)

                        // Sadece bulduğumuz değeri parse et
                        using (JsonDocument doc = JsonDocument.ParseValue(ref reader))
                        {
                            return doc.RootElement.Clone(); // Hafızada bağımsızlaştırıp dönüyoruz
                        }
                    }
                }
            }

            return null; // Hedef element bulunamadı
        }

        public static async Task<JsonElement?> ReadJsonFromStreamAsync(
            Stream stream,
            string[] targetElements,
            string[]? excludeElementNames = null,
            int maxBufferSize = DefaultMaxBufferSize)
        {
            var validTargets = targetElements?
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var excludeSet = excludeElementNames?
                .Where(e => !string.IsNullOrWhiteSpace(e))
                .Select(e => e.Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            byte[] buffer = ArrayPool<byte>.Shared.Rent(4096);
            int bufferCount = 0;

            // Utf8JsonReader yerine durumu (State) saklıyoruz. State bir 'ref struct' DEĞİLDİR.
            JsonReaderState readerState = new JsonReaderState(ReaderOptions);
            bool isFinalBlock = false;
            JsonElement? result = null;

            try
            {
                while (true)
                {
                    int bytesRead = await stream.ReadAsync(buffer.AsMemory(bufferCount, buffer.Length - bufferCount)).ConfigureAwait(false);
                    if (bytesRead == 0)
                    {
                        isFinalBlock = true;
                        if (bufferCount == 0) break;
                    }

                    bufferCount += bytesRead;

                    // KARTLARIN DAĞITILDIĞI YER: Ref içeren operasyonu senkron dış metoda paslıyoruz
                    var processResult = ProcessBuffer(
                        buffer.AsSpan(0, bufferCount),
                        isFinalBlock,
                        readerState,
                        validTargets,
                        excludeSet);

                    // State bilgisini güncelliyoruz
                    readerState = processResult.NextState;

                    if (processResult.MatchedElement.HasValue)
                    {
                        result = processResult.MatchedElement;
                        break; // Hedef bulundu, döngüden çık
                    }

                    int bytesConsumed = (int)processResult.BytesConsumed;
                    if (bytesConsumed > 0)
                    {
                        Buffer.BlockCopy(buffer, bytesConsumed, buffer, 0, bufferCount - bytesConsumed);
                        bufferCount -= bytesConsumed;
                    }
                    else if (bufferCount == buffer.Length)
                    {
                        if (buffer.Length >= maxBufferSize)
                        {
                            throw new JsonException(
                                $"Akıştaki tek bir JSON token'ı izin verilen azami arabellek boyutunu ({maxBufferSize:N0} byte) aştı. " +
                                "Çok büyük bir değer olabilir ya da veri hatalı biçimlendirilmiş olabilir.");
                        }

                        int newSize = (int)Math.Min((long)buffer.Length * 2, maxBufferSize);
                        byte[] newBuffer = ArrayPool<byte>.Shared.Rent(newSize);
                        Buffer.BlockCopy(buffer, 0, newBuffer, 0, bufferCount);
                        ArrayPool<byte>.Shared.Return(buffer);
                        buffer = newBuffer;
                    }

                    if (isFinalBlock) break;
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }

            return result;
        }

        // SENKRON METOT: Bütün 'ref' ve 'Utf8JsonReader' işlemleri burada güvenle döner
        private static ParseResult ProcessBuffer(
            ReadOnlySpan<byte> bufferSpan,
            bool isFinalBlock,
            JsonReaderState currentState,
            HashSet<string> validTargets,
            HashSet<string> excludeSet)
        {
            var reader = new Utf8JsonReader(bufferSpan, isFinalBlock, currentState);
            bool isTargetEmpty = validTargets == null || validTargets.Count == 0;

            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.PropertyName)
                {
                    string propertyName = reader.GetString();

                    if (excludeSet != null && excludeSet.Contains(propertyName))
                    {
                        reader.Skip();
                        continue;
                    }

                    if (isTargetEmpty || validTargets.Contains(propertyName))
                    {
                        if (!reader.Read()) break;

                        using (JsonDocument doc = JsonDocument.ParseValue(ref reader))
                        {
                            return new ParseResult(doc.RootElement.Clone(), reader.BytesConsumed, reader.CurrentState);
                        }
                    }
                }
            }

            return new ParseResult(null, reader.BytesConsumed, reader.CurrentState);
        }

        // Senkron metottan async metoda durum aktarmak için yardımcı struct
        private readonly struct ParseResult
        {
            public JsonElement? MatchedElement { get; }
            public long BytesConsumed { get; }
            public JsonReaderState NextState { get; }

            public ParseResult(JsonElement? matchedElement, long bytesConsumed, JsonReaderState nextState)
            {
                MatchedElement = matchedElement;
                BytesConsumed = bytesConsumed;
                NextState = nextState;
            }
        }
    }
}
