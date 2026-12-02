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
- Elasticsearch: http://localhost:9200
- Redis: API için dahili önbellek servisi (localhost portu açılmaz)

Şirket sayfaları Redis'te iki dakika önbelleğe alınır; şirket değişiklikleri önbellek neslini yeniler. Arayüz liste başlığında SQL Server/Redis kaynağını, cache hit durumunu ve istek süresini gösterir. Elasticsearch indeksi uygulama başlarken SQL Server kayıtlarından oluşturulur ve şirket/senkronizasyon sonuçlarındaki aramaları karşılar. Şirket arama kutusu kullanılan arama motorunu ve süreyi gösterir.

Arama API'si `GET /api/search?q=aranan-metin&type=company` biçiminde kullanılabilir. Şirket aramasında nokta içeren tam domain sorguları birebir eşleşir; noktasız sorgular metin araması yapar. `type=syncResult` senkronizasyon sonuçlarını arar; `limit` parametresi 1-100 aralığında sonuç sayısını belirler.

Şirketleri toplu eklemek için kimlik doğrulamalı `POST /api/companies/bulk` endpoint'ini kullanın. `count` en fazla 1.000.000 olabilir; varsayılan değer 1.000.000'dur. Örnek istek:

```json
{
  "count": 1000000,
  "namePrefix": "company",
  "startIndex": 1,
  "minimumScore": 0,
  "maximumScore": 100
}
```

Şirket adları `company0000001` biçiminde oluşturulur; her birinin `.example` alan adı ve istenen aralıkta rastgele skoru olur. Ekleme SQL Server'da tek işlem olarak yapılır; yinelenen ad aralığı çakışma yanıtı verir.

Performans karşılaştırması için web arayüzündeki **Servis kipleri** sekmesinden Redis ve Elasticsearch'ü çalışma sırasında açıp kapatabilirsiniz. Liste sekmesindeki **Yenile** düğmesiyle tekrar istek atın: Redis açıkken ilk istek cache miss, sonraki istek cache hit; kapalıyken her istek SQL Server'a gider. Arama kutusu, Elasticsearch kipini değiştirdikten sonra mevcut aramayı otomatik olarak yeni motorda çalıştırır ve kullanılan motor/süreyi gösterir. Elasticsearch açılırken arama indeksi SQL Server'dan yenilenir. Bu seçimler yalnızca çalışan API örneği için geçerlidir; API yeniden başladığında başlangıç değeri `.env` dosyasındaki `REDIS_ENABLED` ve `ELASTICSEARCH_ENABLED` ayarlarından alınır.

İsterseniz başlangıç kiplerini `.env` dosyasından da belirleyebilirsiniz:

```powershell
docker compose up -d --build --force-recreate api
```

`REDIS_ENABLED=false` şirket listesini Redis önbelleğini atlayıp doğrudan SQL Server'dan getirir. `ELASTICSEARCH_ENABLED=false` başlangıçta Elasticsearch indeksleme işini devre dışı bırakır; arama API'si aynı kayıt türlerini SQL Server `Contains` sorgularıyla arar. İki anahtar da `true` iken Redis ve Elasticsearch kullanılır. Arayüzde yapılan değişiklikler için API'yi yeniden oluşturmak gerekmez.

Elasticsearch Compose ayarı yerel geliştirme içindir; güvenlik doğrulaması kapalıdır. Bu servisi dış ağa açmayın. `.env` dosyasını Git'e eklemeyin; Compose SQL Server ve OAuth istemci sırlarını bu dosyadan alır.

MCP konteynerini stdio olarak başlatmak için:

```powershell
docker compose --profile mcp run --rm mcp
```

Servisleri durdurmak:

```powershell
docker compose down
```

SQL Server ve Elasticsearch verilerini de silmek için:

```powershell
docker compose down -v
```
