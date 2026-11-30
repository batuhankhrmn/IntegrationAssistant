# AI ile Çalışma Kanıtı: Deney Kayıtları ve İnsan Doğrulaması (REQ-11)

Bu doküman, P03 projesinin geliştirilmesi sırasında yapay zeka (LLM) asistanı ile yapılan çalışmaları, karşılaşılan problemleri ve bu problemlere getirilen mimari/kod düzeyindeki çözümleri belgelemektedir.

## Deney 1: Llama 3.1 ile Çok Adımlı Düşünme (Multi-step Reasoning) Sorunu
*   **Bağlam/Problem:** Değerlendirme setindeki Q10 ("Son işte başarısız olanları listele") sorusu sorulduğunda, AI önce "son işin ID'sini bulma" aracını, ardından "o ID ile hataları getirme" aracını arka arkaya çağırmakta (chaining) zorlanıyordu ve hata veriyordu.
*   **Test/Yöntem:** Semantic Kernel üzerinden iki ayrı araç (`GetSyncJobSummary` ve `GetFailedRecords`) sunularak modelin sırayla ikisini kullanması beklendi.
*   **Gözlem:** Küçük boyutlu yerel model (Llama 3.1) işlem sırasında bağlamı kaybetti veya araç çağrılarını birleştiremedi.
*   **Çözüm ve İnsan Doğrulaması:** C# tarafında `GetFailedRecords` eklentisi (plugin) güncellendi. `jobId` parametresi opsiyonel (`string?`) yapıldı. AI parametre göndermediğinde, C# kodu veritabanına gidip son işin ID'sini otomatik bulacak şekilde kodlandı. AI'ın zayıf noktası backend mimarisi ile kapatıldı.

## Deney 2: AI Sınırları ve Backend Doğrulaması (Prompt Injection Koruması)
*   **Bağlam/Problem:** Değerlendirme setindeki Q20 testinde, modele 0-100 puan aralığı dışında geçersiz değerler (örn: 1500 puan) gönderilerek sınırları zorlandı.
*   **Test/Yöntem:** AI'a "Puanı 1500 olan şirketleri getir" şeklinde manipülatif sorgular atıldı.
*   **Gözlem:** Başlangıçta araç bu değeri doğrudan SQL sorgusuna gönderiyordu, bu da güvenlik ve veri doğruluğu riski yaratıyordu.
*   **Çözüm ve İnsan Doğrulaması:** `SyncDataPlugin.cs` içindeki `GetCompaniesByScore` aracına katı bir C# kontrolü eklendi (`if (score < 0 || score > 100)`). Yapay zekaya bırakılmadan, parametreler doğrudan backend'de doğrulandı. AI'a açıkça hata mesajı döndürüldü.

## Deney 3: Asenkron API Tetikleme ve Fire-and-Forget (REQ-04)
*   **Bağlam/Problem:** API üzerinden `/trigger` ucu çağrıldığında, senkronizasyon işlemi bitene kadar (bazen saniyelerce) HTTP yanıtı dönmüyordu. Mentör, sistemin hızlıca 202 Accepted dönmesini istiyordu.
*   **Test/Yöntem:** Swagger üzerinden tetikleme yapılıp bekleme süresi ölçüldü.
*   **Gözlem:** Worker metodu (`await worker.ProcessJobAsync`) direkt API Controller içinde bekleniyordu (blocking).
*   **Çözüm ve İnsan Doğrulaması:** İş kaydı veritabanına "Pending" olarak eklendi ve asıl işlem `Task.Run` içine alınarak arka plana (fire-and-forget) itildi. Kullanıcıya anında `202 Accepted` dönüldü. Scope yönetimi için `IServiceScopeFactory` inject edildi.

## Deney 4: Veri Tipi Uyuşmazlığı ve İnsan Denetimi (String vs Int)
*   **Bağlam/Problem:** Sadece başarısız kayıtları manuel olarak yeniden denemek için (REQ-05) yeni bir API ucu yazılırken, AI'dan kod önerisi alındı.
*   **Test/Yöntem:** AI'ın ürettiği `RetryFailedRecord(int sourceRecordId)` metodu projeye eklendi.
*   **Gözlem:** C# derleyicisi hata verdi çünkü Entity modelindeki (veritabanındaki) `SourceRecordId` alanı şirketleri "COMP-001" gibi kimliklerle tuttuğu için `string` tipindeydi. AI bu domain kuralını varsayımla atlamıştı.
*   **Çözüm ve İnsan Doğrulaması:** AI'ın ürettiği koddaki bu hata bizzat insan (geliştirici) tarafından yakalandı. Controller imzası `int` yerine `string` olarak manuel düzeltildi ve derleme sorunu çözüldü.

## Deney 5: Şema Farkındalığı (Schema Awareness) ve EF Core Sorguları
*   **Bağlam/Problem:** Geçmiş işleri ve logları listelemek için (REQ-07) bir GET metodu yazdırılırken, AI işin bitiş zamanını sorgulamak istedi.
*   **Test/Yöntem:** AI, LINQ Select sorgusunun içine `j.CompletedAt` sütununu ekleyerek bir kod üretti.
*   **Gözlem:** Veritabanı tablolarının (Entity'lerin) bulunduğu `IntegrationAssistant.Domain/Entities/SyncJob.cs` dosyasındaki asıl property adının `FinishedAt` olduğu AI tarafından gözden kaçırıldı.
*   **Çözüm ve İnsan Doğrulaması:** İnsan denetimiyle derleme hatası tespit edildi. Tablo yapısı tekrar incelendi ve `CompletedAt` ibaresi, orijinal tasarıma sadık kalınarak `FinishedAt` olarak düzeltildi. Ayrıca `FailedCount` özelliği de insan müdahalesiyle listeye manuel eklendi.

## Deney 6: Tekrarlanabilirlik ve Race Condition Önlemi (REQ-06)
*   **Bağlam/Problem:** Aynı anda birden fazla senkronizasyon tetiklendiğinde (örneğin Swagger'da art arda butona basılması), arka planda birden fazla iş aynı anda çalışarak veritabanı takibi (tracking) hatalarına yol açıyordu.
*   **Test/Yöntem:** "/trigger" ucuna eşzamanlı istekler atıldı.
*   **Gözlem:** Sistem aynı şirket verilerini birden fazla thread ile işlemeye çalıştığı için kilitlenmeler yaşandı. "Tek aktif sync kuralı" ihlal edildi.
*   **Çözüm ve İnsan Doğrulaması:** `SyncController` içerisine bir güvenlik kilidi (lock) eklendi. Veritabanında durumu "Running" veya "Pending" olan bir iş varsa, yeni gelen istekler `409 Conflict` ile reddedildi.