using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace DSO.Core.JsonSafeReader
{
    /// <summary>
    /// JsonSafeReader için hızlı, bağımlılıksız (xUnit/NUnit gerektirmeyen) duman (smoke) testleri.
    /// Amaç: her public API'nin en azından bir kez çalıştığını ve kritik düzeltmelerin
    /// (chunk sınırı hatası, BOM, maxBufferSize, güvenli encoding vb.) beklendiği gibi
    /// davrandığını hızlıca doğrulamak. Gerçek bir CI hattında xUnit/NUnit'e taşınması önerilir.
    /// </summary>
    public static class JsonSafeReaderTests
    {
        private class TestCustomer
        {
            public int Id { get; set; }
            public string Name { get; set; } = string.Empty;
        }

        private static int _passCount;
        private static int _failCount;

        public static void Run()
        {
            _passCount = 0;
            _failCount = 0;

            Console.WriteLine("========== JsonSafeReader Testleri ==========");

            Test_ReadSectionAsElement_String();
            Test_ReadJsonFromString_Target();
            Test_ReadJsonFromString_Exclude();
            Test_ReadJsonFromBytes_Direct();
            Test_ReadJsonFromString_Bom();

            Test_DeserializeFromString();
            Test_DeserializeFromBytes();
            Test_DefaultOptions_Sanity();

            Test_ReadJsonFromStreamAsync().GetAwaiter().GetResult();
            Test_DeserializeFromStreamAsync().GetAwaiter().GetResult();

            Test_ReadSectionAsElementFromFilePath_Simple();
            Test_ReadSectionAsElementFromFilePath_ChunkBoundary(); // <-- Madde 2 kritik düzeltme testi
            Test_ReadSectionAsElementFromFilePath_Bom();

            Test_GetAppSetting_FromBytes();
            Test_GetAppSetting_InvalidUtf8Bytes_DoesNotThrow();

            Test_FileNotFound_HasCorrectMessage();
            Test_EmptyByteArray_ThrowsArgumentException();
            Test_NullByteArray_ThrowsArgumentNullException();

            Test_MaxBufferSize_Exceeded_ThrowsJsonException();

            Console.WriteLine("==============================================");
            Console.WriteLine($"Toplam: {_passCount + _failCount}  Başarılı: {_passCount}  Başarısız: {_failCount}");
            Console.WriteLine("==============================================");
        }

        // ---------------------------------------------------------------
        // Yardımcılar
        // ---------------------------------------------------------------

        private static void Check(string testName, bool condition, string? detail = null)
        {
            if (condition)
            {
                _passCount++;
                Console.WriteLine($"PASS: {testName}");
            }
            else
            {
                _failCount++;
                Console.WriteLine($"FAIL: {testName}" + (detail != null ? $" ({detail})" : string.Empty));
            }
        }

        private static void CheckThrows<TException>(string testName, Action action) where TException : Exception
        {
            try
            {
                action();
                Check(testName, false, $"beklenen {typeof(TException).Name} fırlatılmadı");
            }
            catch (TException)
            {
                Check(testName, true);
            }
            catch (Exception ex)
            {
                Check(testName, false, $"beklenen {typeof(TException).Name} yerine {ex.GetType().Name} geldi: {ex.Message}");
            }
        }

        private const string SampleJson = "{\r\n    \"customer\": { \"Id\": 101, \"Name\": \"Ayşe Yılmaz\" },\r\n    \"order\": { \"OrderId\": 5001, \"Total\": 199.90 },\r\n    \"secret\": { \"Token\": \"gizli-yer-buraya-yazilmamali\" }\r\n}";

        // ---------------------------------------------------------------
        // 1) String tabanlı bölüm okuma
        // ---------------------------------------------------------------

        private static void Test_ReadSectionAsElement_String()
        {
            JsonElement? element = JsonSafeReader.ReadSectionAsElement(SampleJson, "customer");

            Check("ReadSectionAsElement - bulundu", element.HasValue);
            if (!element.HasValue) return;

            TestCustomer? customer = JsonSerializer.Deserialize<TestCustomer>(element.Value.GetRawText());
            Check("ReadSectionAsElement - Id", customer?.Id == 101);
            Check("ReadSectionAsElement - Name", customer?.Name == "Ayşe Yılmaz");
        }

        private static void Test_ReadJsonFromString_Target()
        {
            JsonElement? element = JsonSafeReader.ReadJsonFromString(SampleJson, new[] { "customer" });

            Check("ReadJsonFromString(target) - bulundu", element.HasValue);
            if (!element.HasValue) return;

            TestCustomer? customer = JsonSerializer.Deserialize<TestCustomer>(element.Value.GetRawText());
            Check("ReadJsonFromString(target) - Id/Name", customer?.Id == 101 && customer.Name == "Ayşe Yılmaz");
        }

        private static void Test_ReadJsonFromString_Exclude()
        {
            // "secret" hariç tutulup ilk bulunan elementin döndüğü senaryo:
            // targetElements boş bırakılırsa (isTargetEmpty), reader ilk property'yi (exclude edilmeyen) döndürür.
            JsonElement? element = JsonSafeReader.ReadJsonFromString(SampleJson, Array.Empty<string>(), "customer", "order");

            Check("ReadJsonFromString(exclude) - customer/order atlanıp secret bulundu",
                element.HasValue && element.Value.TryGetProperty("Token", out _));
        }

        private static void Test_ReadJsonFromBytes_Direct()
        {
            byte[] bytes = Encoding.UTF8.GetBytes(SampleJson);
            JsonElement? element = JsonSafeReader.ReadJsonFromBytes(bytes, new[] { "order" });

            Check("ReadJsonFromBytes - order.OrderId",
                element.HasValue && element.Value.TryGetProperty("OrderId", out var orderId) && orderId.GetInt32() == 5001);
        }

        private static void Test_ReadJsonFromString_Bom()
        {
            // UTF-8 BOM'lu bir JSON string'i simüle ediyoruz (Madde 9: TrimUtf8Bom).
            string jsonWithBom = "\uFEFF" + SampleJson;
            JsonElement? element = JsonSafeReader.ReadJsonFromString(jsonWithBom, new[] { "customer" });

            Check("ReadJsonFromString - BOM'lu içerik doğru parse edildi", element.HasValue);
        }

        // ---------------------------------------------------------------
        // 2) Tip bazlı deserializasyon
        // ---------------------------------------------------------------

        private static void Test_DeserializeFromString()
        {
            TestCustomer? customer = JsonSafeReader.DeserializeFromString<TestCustomer>(SampleJson, new[] { "customer" });

            Check("DeserializeFromString - Id", customer?.Id == 101);
            Check("DeserializeFromString - Name", customer?.Name == "Ayşe Yılmaz");
        }

        private static void Test_DeserializeFromBytes()
        {
            byte[] bytes = Encoding.UTF8.GetBytes(SampleJson);
            TestCustomer? customer = JsonSafeReader.DeserializeFromBytes<TestCustomer>(bytes, new[] { "customer" });

            Check("DeserializeFromBytes - Id", customer?.Id == 101);
            Check("DeserializeFromBytes - Name", customer?.Name == "Ayşe Yılmaz");
        }

        private static void Test_DefaultOptions_Sanity()
        {
            var options = JsonSafeReader.DefaultOptions;
            Check("DefaultOptions - PropertyNameCaseInsensitive", options.PropertyNameCaseInsensitive);
            Check("DefaultOptions - AllowTrailingCommas", options.AllowTrailingCommas);
        }

        // ---------------------------------------------------------------
        // 3) Stream tabanlı okuma
        // ---------------------------------------------------------------

        private static async Task Test_ReadJsonFromStreamAsync()
        {
            byte[] bytes = Encoding.UTF8.GetBytes(SampleJson);
            using var ms = new MemoryStream(bytes);

            JsonElement? element = await JsonSafeReader.ReadJsonFromStreamAsync(ms, new[] { "customer" });

            Check("ReadJsonFromStreamAsync - bulundu",
                element.HasValue && element.Value.GetProperty("Id").GetInt32() == 101);
        }

        private static async Task Test_DeserializeFromStreamAsync()
        {
            byte[] bytes = Encoding.UTF8.GetBytes(SampleJson);
            using var ms = new MemoryStream(bytes);

            TestCustomer? customer = await JsonSafeReader.DeserializeFromStreamAsync<TestCustomer>(ms, new[] { "customer" });

            Check("DeserializeFromStreamAsync - Id/Name", customer?.Id == 101 && customer.Name == "Ayşe Yılmaz");
        }

        // ---------------------------------------------------------------
        // 4) Dosya tabanlı okuma (+ kritik chunk sınırı testi)
        // ---------------------------------------------------------------

        private static void Test_ReadSectionAsElementFromFilePath_Simple()
        {
            string tempFile = Path.GetTempFileName();
            try
            {
                File.WriteAllText(tempFile, SampleJson, new UTF8Encoding(false));

                JsonElement? element = JsonSafeReader.ReadSectionAsElementFromFilePath(tempFile, "customer");

                Check("ReadSectionAsElementFromFilePath - bulundu",
                    element.HasValue && element.Value.GetProperty("Id").GetInt32() == 101);
            }
            finally
            {
                File.Delete(tempFile);
            }
        }

        // KRİTİK TEST: hedef property'nin tam olarak 4096 byte'lık chunk sınırına denk gelecek
        // şekilde konumlandığı bir dosya üretiyoruz. Düzeltmeden önceki kod bu senaryoda
        // veriyi sessizce kaybediyor ya da yanlış sonuç üretiyordu (bkz. Madde 2).
        private static void Test_ReadSectionAsElementFromFilePath_ChunkBoundary()
        {
            const int chunkSize = 4096;

            // "target" property'sinin anahtarı tam olarak chunkSize sınırına denk gelsin diye
            // önündeki padding'i hesaplıyoruz: {"padding":"<N x karakter>","target":{...}}
            string prefix = "{\"padding\":\"";
            string suffix = "\",\"target\":{\"Id\":777,\"Name\":\"Sınır Testi\"}}";
            int paddingLength = chunkSize - prefix.Length - 2; // "target" anahtarı tam sınıra denk gelsin
            string padding = new string('x', paddingLength);

            string json = prefix + padding + suffix;

            // "target" anahtarının başlangıç byte offset'i chunkSize'a çok yakın olmalı;
            // bu da property adının/değerinin ilk 4096 byte'lık okumanın ortasında bölünmesini sağlar.
            int targetKeyOffset = Encoding.UTF8.GetByteCount(prefix + padding);
            bool straddlesBoundary = targetKeyOffset >= chunkSize - 10 && targetKeyOffset <= chunkSize + 10;

            string tempFile = Path.GetTempFileName();
            try
            {
                File.WriteAllText(tempFile, json, new UTF8Encoding(false));

                JsonElement? element = JsonSafeReader.ReadSectionAsElementFromFilePath(tempFile, "target");

                Check("ChunkBoundary - test senaryosu gerçekten sınırı zorluyor mu", straddlesBoundary,
                    $"targetKeyOffset={targetKeyOffset}, chunkSize={chunkSize}");

                Check("ChunkBoundary - element bulundu (veri kaybı yok)", element.HasValue);

                if (element.HasValue)
                {
                    TestCustomer? result = JsonSerializer.Deserialize<TestCustomer>(element.Value.GetRawText());
                    Check("ChunkBoundary - Id doğru okundu", result?.Id == 777);
                    Check("ChunkBoundary - Name doğru okundu", result?.Name == "Sınır Testi");
                }
            }
            finally
            {
                File.Delete(tempFile);
            }
        }

        private static void Test_ReadSectionAsElementFromFilePath_Bom()
        {
            string tempFile = Path.GetTempFileName();
            try
            {
                // UTF8Encoding(true) -> BOM'lu yazar
                File.WriteAllText(tempFile, SampleJson, new UTF8Encoding(true));

                JsonElement? element = JsonSafeReader.ReadSectionAsElementFromFilePath(tempFile, "order");

                Check("ReadSectionAsElementFromFilePath - BOM'lu dosya doğru parse edildi",
                    element.HasValue && element.Value.GetProperty("OrderId").GetInt32() == 5001);
            }
            finally
            {
                File.Delete(tempFile);
            }
        }

        // ---------------------------------------------------------------
        // 5) "Safe" (tolerant) encoding
        // ---------------------------------------------------------------

        private static void Test_GetAppSetting_FromBytes()
        {
            byte[] bytes = Encoding.UTF8.GetBytes(SampleJson);
            JsonElement result = JsonSafeReader.GetAppSettingAsync(bytes).GetAwaiter().GetResult();

            Check("GetAppSettingAsync(byte[]) - customer.Id",
                result.GetProperty("customer").GetProperty("Id").GetInt32() == 101);
        }

        private static void Test_GetAppSetting_InvalidUtf8Bytes_DoesNotThrow()
        {
            // Kasıtlı olarak geçersiz bir UTF-8 byte dizisi ("Name" değerinin içine 0xFF, 0xFE gömüyoruz).
            string validPart = "{\"customer\":{\"Id\":1,\"Name\":\"Bozuk-";
            byte[] validBytes = Encoding.UTF8.GetBytes(validPart);
            byte[] invalidSequence = { 0xFF, 0xFE }; // geçerli bir UTF-8 devamı değil
            byte[] closingBytes = Encoding.UTF8.GetBytes("\"}}");

            byte[] corrupted = new byte[validBytes.Length + invalidSequence.Length + closingBytes.Length];
            Buffer.BlockCopy(validBytes, 0, corrupted, 0, validBytes.Length);
            Buffer.BlockCopy(invalidSequence, 0, corrupted, validBytes.Length, invalidSequence.Length);
            Buffer.BlockCopy(closingBytes, 0, corrupted, validBytes.Length + invalidSequence.Length, closingBytes.Length);

            using var traceListener = new TextWriterTraceListener();
            Trace.Listeners.Add(traceListener);
            try
            {
                JsonElement result = JsonSafeReader.GetAppSettingAsync(corrupted).GetAwaiter().GetResult();

                Check("GetAppSettingAsync(byte[]) - geçersiz UTF-8'de exception fırlatmadı (sessizce toleranslı)", true);
                Check("GetAppSettingAsync(byte[]) - geçersiz UTF-8 sonrası hâlâ parse edilebiliyor",
                    result.GetProperty("customer").GetProperty("Id").GetInt32() == 1);
                Check("GetAppSettingAsync(byte[]) - geçersiz byte tespiti Trace'e düşürüldü (Madde 8)",
                    traceListener.ToString().Contains("geçersiz UTF-8"));
            }
            catch (Exception ex)
            {
                Check("GetAppSettingAsync(byte[]) - geçersiz UTF-8'de exception fırlatmadı", false, ex.Message);
            }
            finally
            {
                Trace.Listeners.Remove(traceListener);
            }
        }

        // ---------------------------------------------------------------
        // 6) Hata senaryoları
        // ---------------------------------------------------------------

        private static void Test_FileNotFound_HasCorrectMessage()
        {
            string missingPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");

            try
            {
                JsonSafeReader.GetAppSetting(missingPath);
                Check("FileNotFoundException - fırlatıldı mı", false, "hiç exception fırlatılmadı");
            }
            catch (FileNotFoundException ex)
            {
                // Madde 5: mesaj artık gerçek bir açıklama içermeli, sadece dosya yolu değil.
                bool messageIsMeaningful = ex.Message.Contains("bulunamadı", StringComparison.OrdinalIgnoreCase);
                bool fileNameSet = string.Equals(ex.FileName, missingPath, StringComparison.OrdinalIgnoreCase);

                Check("FileNotFoundException - mesaj anlamlı (Madde 5)", messageIsMeaningful, ex.Message);
                Check("FileNotFoundException - FileName doğru set edilmiş", fileNameSet);
            }
        }

        private static void Test_EmptyByteArray_ThrowsArgumentException()
        {
            CheckThrows<ArgumentException>("GetAppSettingAsync(byte[]) - boş dizi ArgumentException fırlatmalı (Madde 4)", () =>
            {
                JsonSafeReader.GetAppSettingAsync(Array.Empty<byte>()).GetAwaiter().GetResult();
            });
        }

        private static void Test_NullByteArray_ThrowsArgumentNullException()
        {
            CheckThrows<ArgumentNullException>("GetAppSettingAsync(byte[]) - null dizi ArgumentNullException fırlatmalı", () =>
            {
                JsonSafeReader.GetAppSettingAsync((byte[])null!).GetAwaiter().GetResult();
            });
        }

        // ---------------------------------------------------------------
        // 7) maxBufferSize üst sınırı (Madde 10)
        // ---------------------------------------------------------------

        private static void Test_MaxBufferSize_Exceeded_ThrowsJsonException()
        {
            // 20 KB'lık bir değer üretip, azami arabellek boyutunu kasıtlı olarak 8 KB ile sınırlıyoruz.
            string bigValue = new string('y', 20 * 1024);
            string json = $"{{\"target\":\"{bigValue}\"}}";

            string tempFile = Path.GetTempFileName();
            try
            {
                File.WriteAllText(tempFile, json, new UTF8Encoding(false));

                CheckThrows<JsonException>("ReadSectionAsElementFromFilePathAsync - maxBufferSize aşımı JsonException fırlatmalı", () =>
                {
                    JsonSafeReader.ReadSectionAsElementFromFilePathAsync(tempFile, "target", maxBufferSize: 8 * 1024)
                        .GetAwaiter().GetResult();
                });
            }
            finally
            {
                File.Delete(tempFile);
            }
        }
    }
}
