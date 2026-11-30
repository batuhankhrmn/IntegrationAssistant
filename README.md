# Integration Assistant

Integration Assistant application for managing company integrations and synchronization.

## Docker Compose ile calistirma

Tum uygulama bileşenlerini tek komutla ayağa kaldırmak için:

```powershell
Copy-Item .env.example .env
# Düzenleyip SQL_SA_PASSWORD ve INTEGRATION_API_CLIENT_SECRET değerlerini değiştirin.
docker compose up --build
```

- Web arayuzu: http://localhost:5173
- API: http://localhost:8080
- Swagger: http://localhost:8080/swagger
- Mock API: http://localhost:5012
- SQL Server: localhost:1433

`.env` dosyasını Git'e eklemeyin; Compose SQL Server ve OAuth istemci sırlarını bu dosyadan alır.

MCP konteynerini stdio olarak başlatmak için:

```powershell
docker compose --profile mcp run --rm mcp
```

Servisleri durdurmak:

```powershell
docker compose down
```

Veritabanı verilerini de silmek için:

```powershell
docker compose down -v
```
