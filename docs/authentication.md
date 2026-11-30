# Yerel kimlik doğrulama

Kimlik altyapısı uygulamanın içindedir; Docker veya Keycloak gerekmez.
ASP.NET Core Identity kullanıcıları, parolaları ve passkey'leri mevcut SQL
Server veritabanında saklar. OpenIddict OAuth 2.0 / OpenID Connect
Authorization Code + PKCE, refresh token ve uygulama oturumuyla SSO sağlar.

## Yerel test

Ön koşullar: .NET 10 SDK ve `appsettings.json` içindeki bağlantı dizesine göre
çalışan SQL Server.

Swagger istemci sırrını kaynak dosyalara yazmak yerine .NET User Secrets ile
ayarlayın:

```powershell
dotnet user-secrets init --project IntegrationAssistant.API\IntegrationAssistant.API.csproj
dotnet user-secrets set "OpenIddict:SwaggerClientSecret" "<güçlü-bir-sır>" --project IntegrationAssistant.API\IntegrationAssistant.API.csproj
```

1. HTTPS geliştirme sertifikasını güvenilir yapın:

   ```powershell
   dotnet dev-certs https --trust
   ```

2. API'yi HTTPS profiliyle başlatın:

   ```powershell
   dotnet run --project IntegrationAssistant.API\IntegrationAssistant.API.csproj --launch-profile https
   ```

   Development ortamında veritabanı migration'ları uygulanır ve Swagger OIDC
   istemcisi oluşturulur.

3. `https://localhost:7246/account/register` adresinden yerel bir test hesabı
   oluşturun. Kayıt sayfası yalnızca Development ortamında açıktır; parola en
   az 12 karakter olmalı, büyük/küçük harf, rakam ve özel karakter içermelidir.
4. `https://localhost:7246/account/passkeys` sayfasında **Passkey kaydet**
   seçeneğiyle Windows Hello, güvenlik anahtarı veya desteklenen bir
   authenticator kullanarak passkey ekleyin.
5. `https://localhost:7246/swagger` sayfasının en üstündeki **Authorize**
   düğmesine basın (endpoint listesindeki `/connect/authorize` işlemi değil).
   Açılan pencerede `openid`, `profile` ve `email` izinlerini (veya **select
   all** seçeneğini) işaretleyip penceredeki **Authorize** düğmesine basın;
   ardından test hesabıyla giriş yapın. Giriş penceresi açılmazsa tarayıcıda
   `localhost` için açılır pencerelere izin verin. Swagger authorization code +
   PKCE ile access token alır. Örneğin `GET /api/company` isteği geçerli token
   ile çalışmalıdır.
   Token olmadan API çağrıları reddedilir (OpenIddict Bearer doğrulaması
   `403` döndürür).

Yerel OIDC issuer `https://localhost:7246/` olarak ayarlanmıştır. Farklı port
veya host kullanıyorsanız `OpenIddict:Issuer` ve Swagger redirect URI'sini
eşleştirin. Passkey işlemleri güvenli origin gerektirir; tarayıcıda HTTPS
kullanın.

## Üretim notları

Üretimde açık kayıt kapalıdır. Veritabanını dağıtımdan önce migration ile
güncelleyin ve `OpenIddict:CertificatePath` ile
`OpenIddict:CertificatePassword` ayarlarını güvenli bir sertifikaya/secret
store'a bağlayın. Geliştirme sertifikaları üretim için kullanılmaz. SCIM
provisioning henüz eklenmemiştir.
