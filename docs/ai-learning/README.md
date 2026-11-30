# AI Destekli Entegrasyon Asistanı (P03)

Bu proje, bir şirketin tedarikçi risk puanlarını simüle edilmiş bir dış API'den (Mock API) çekerek senkronize eden ve bu verileri yerel bir Yapay Zeka asistanı (Ollama & Semantic Kernel) ile sorgulamayı sağlayan N-Katmanlı (Clean Architecture) bir .NET 8 uygulamasıdır.

## 🚀 Mimari ve Teknik Tercihler
*   **Backend:** ASP.NET Core Web API, C#
*   **Mimari:** Clean Architecture (API, Application, Domain, Infrastructure)
*   **Veritabanı:** Entity Framework Core (SQL Server) + Repository Pattern
*   **Hata Yönetimi (Resilience):** Polly (Exponential Backoff ve Retry mekanizması)
*   **Arka Plan İşlemleri:** `BackgroundService` (Hosted Service) üzerinden otomatik senkronizasyon.
*   **AI Entegrasyonu:** Microsoft Semantic Kernel
*   **Yerel LLM:** Ollama (Llama 3.1) - Tamamen çevrimdışı ve gizlilik odaklı.

## ⚙️ Kurulum ve Çalıştırma

### Ön Koşullar
*   .NET 9 SDK
*   SQL Server (LocalDB veya standart kurulum)
*   [Ollama](https://ollama.com/) (Yapay zeka asistanı için)

### Adım 1: Veritabanı ve Seed Veriler
Uygulama, Entity Framework Core kullanmaktadır ve çalıştığında veritabanını otomatik olarak oluşturup 30 adet kurgusal şirket verisini (Seed Data) yükleyecek şekilde yapılandırılmıştır. Ek bir migration komutuna gerek yoktur.
Bağlantı dizesi (Connection String) `IntegrationAssistant.API/appsettings.json` içinden `DefaultConnection` adıyla değiştirilebilir.

### Adım 2: Modelin Başlatılması
Arka planda AI asistanının çalışabilmesi için terminalde şu komutu çalıştırın:
```bash
ollama run llama3.1