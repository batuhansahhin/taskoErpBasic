# Tasko ERP Basic

Mağaza, e-ticaret vitrini (B2C) ve pazaryeri satışını tek bir ERP çekirdeğinde toplayan kanal ürünü.
Tüm kanallar ayrı muhasebe tutmaz; her satış ve alış aynı çekirdeğe (stok, cari, banka/kasa, masraf) standart hareket üretir.

| Yüzey | Adres | Kullanıcı |
|---|---|---|
| ERP paneli | `/panel` | Personel (rol bazlı) |
| B2C vitrin | `/` | Müşteri (panel kimliğinden ayrı hesap) |

## Kapsam

**Basic paket:** stok, müşteri, tedarikçi, kasa, banka, havale, masraf, cari ekstre ve bu çekirdeğe bağlı satış kanalları.

| Menü | İçerik |
|---|---|
| Stok Yönetimi | Stok kartları, kategoriler, depolar; devir girişi, manuel giriş, sayım |
| Satış Kanalları | Mağaza satışı; gelen siparişler, paketleme ve etiket, iade, e-faturalar; fiyat ve kampanya; B2C vitrin; pazaryeri |
| Finans Yönetimi | Müşteri, tedarikçi, kasa, banka ve masraf kartları; finans fişleri (tahsilat, ödeme, havale, masraf) |
| Raporlar | Stok hareket listesi, envanter ve maliyet, ürün ekstresi; cari hareket listesi, cari bakiye ve ekstre; satış ve kârlılık |
| Temel Veriler & Ayarlar | Şirket bilgileri, kart açma ve fiş kalıpları, personel ve yetkiler, banka tanımları, görünüm |

- Para birimi yalnız TL.
- Ayrı fatura ekranı yoktur; fatura mal kabul ve kanal satışı içinde, e-arşiv havuzuna bağlı ele alınır.
- **Lite** ayrı bir üründür; bekleyen işler [docs/LITE-BACKLOG.md](docs/LITE-BACKLOG.md) dosyasındadır.

## Teknoloji

| Katman | Teknoloji |
|---|---|
| Backend | .NET 10, Clean Architecture, Minimal API, MediatR, EF Core (SQL Server), FluentValidation, ASP.NET Core Identity (cookie) |
| Frontend | React 19, Vite, TypeScript (strict), CoreUI |
| Test | NUnit; Functional testler SQLite üzerinde çalışır (Docker gerekmez) |

```
src/
  Domain/          Entity, enum, domain kuralları (DocumentPostingRules, NumberSeriesCatalog ...)
  Application/     Command/query, doğrulama, yetki, manuel mapping
  Infrastructure/  EF Core DbContext, konfigürasyon, migration, seed ve kurulum
  Web/             Minimal API uçları (Endpoints/) ve React istemcisi (ClientApp/)
tests/
  Domain.UnitTests, Application.UnitTests, Application.FunctionalTests, ...
docs/              Yetki matrisi, giriş/yetki rehberi, yol haritası
```

## Yerel çalıştırma

Gereksinimler: .NET 10 SDK, Node.js, SQL Server. Docker ve Aspire (`src/AppHost`) geliştirmede kullanılmaz.

1. Bağlantı dizesini ve geliştirme yöneticisini User Secrets'a yazın (repoda parola tutulmaz):

   ```powershell
   dotnet user-secrets set "ConnectionStrings:TaskoDb" "<bağlantı dizesi>" --project src/Web
   dotnet user-secrets set "Seed:AdminEmail" "<e-posta>" --project src/Web
   dotnet user-secrets set "Seed:AdminPassword" "<parola>" --project src/Web
   ```

   Yönetici ayarı verilmezse `administrator@localhost` / `Administrator1!` açılır ve ilk girişte parola değişimi istenir.

2. API'yi başlatın (migration ve geliştirme seed'i açılışta uygulanır):

   ```powershell
   dotnet run --project src/Web --launch-profile http
   ```

   API: `http://localhost:5106`

3. Ön yüzü ayrı bir terminalde başlatın:

   ```powershell
   cd src/Web/ClientApp
   npm install
   npm start
   ```

   Panel: `http://localhost:5188/panel` (Vite, `/api` isteklerini `:5106`'ya yönlendirir)

## Canlı ortam kurulumu

Geliştirme seed'i yalnız Development ortamında çalışır. Diğer ortamlarda açılışta:

- roller oluşturulur;
- firma yoksa boş çekirdek açılır (firma, `Merkez Depo`, `000` kategorisi);
- Yönetici rolünde kimse yoksa `Bootstrap:AdminEmail` ve `Bootstrap:AdminPassword` ayarlarından ilk yönetici oluşturulur. Bu hesap ilk girişte parolasını değiştirir.

Panelde kayıt kapalıdır; personeli yönetici `Personel & Yetkiler` ekranından açar. Parolasını unutan personelin parolasını yönetici sıfırlar.

## Roller

| Rol | Yetki |
|---|---|
| `Administrator` | Tüm ekranlar ve ayarlar |
| `StockClerk` | Stok, depo, sayım |
| `Finance` | Cari, banka/kasa, masraf, e-arşiv |
| `B2CManager` | B2C vitrin ve pazaryeri |

Ayrıntılı matris: [docs/RBAC-MATRIX.md](docs/RBAC-MATRIX.md). Giriş ve personel akışı: [docs/TASKO-GIRIS-YETKI-PERSONEL-KOD-REHBERI.md](docs/TASKO-GIRIS-YETKI-PERSONEL-KOD-REHBERI.md).

## Doğrulama

| Değişen | Komut |
|---|---|
| Backend | `dotnet build` (0 hata, 0 uyarı; uyarılar hata sayılır) ve `dotnet test` |
| Frontend | `src/Web/ClientApp` içinde `npx tsc --noEmit` ve `npm run build` |

`tests/Web.AcceptanceTests` çalışan uygulama ve tarayıcı ister; diğer test projeleri bağımsız çalışır.

## Geliştirme kuralları

Katman sınırları, sayfa şablonu ve iş kuralları [CLAUDE.md](CLAUDE.md) ve `.claude/rules/` altındadır. Öne çıkanlar:

- Her command/query ve uç bir rol taşır.
- Enum sayısal değerleri kaydırılmaz.
- Mapping manueldir.
- `web-api-client.ts` ve `wwwroot/openapi/v1.json` elle düzenlenmez.
- Stok hareketleri tek `StockDocument` yapısıyla tutulur.
