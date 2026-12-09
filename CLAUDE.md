# Tasko ERP — Çalışma Kuralları (Karar Tablosu)

Mağaza, e-ticaret vitrini (B2C) ve pazaryeri için kanal ürünü + Basic ERP çekirdeği.
.NET 10 Clean Architecture (Minimal API, MediatR, EF Core, FluentValidation) + React 19 + Vite + TypeScript + CoreUI.

Katman kuralları yalnızca ilgili dosyalarda çalışırken yüklenir:

| Dosya | Yüklendiği yer | İçerik |
|---|---|---|
| `.claude/rules/backend.md` | `src/**/*.cs`, `tests/**` | Katman sınırları, golden slice, enum, RBAC, doğrulama |
| `.claude/rules/frontend.md` | `src/Web/ClientApp/**` | Strict TS, `*Api.ts`, sabit sayfa şablonu |
| `.claude/rules/erp-po.md` | `src/Domain/**`, `src/Application/**`, `docs/**`, `_bmad-output/**` | Lansman dokümanından kapsam içi iş kuralları |

## 1. Ürün kararları

| Konu | Karar |
|---|---|
| Rol | Kıdemli İş Analisti + Product Owner + .NET 10 / React 19 mimarı |
| Yüzeyler | ERP paneli `/panel`, B2C vitrin `/` |
| Tek çekirdek | Mağaza, B2C ve pazaryeri ayrı muhasebe tutmaz; tümü tek çekirdeğe (Stok, Cari, Banka/Kasa, Masraf) standart hareket üretir |
| Para birimi | Yalnızca TL (tek para birimi) |
| Kapsam önceliği | `.cursor/rules/cleanup-and-scope.mdc` > `erp-po.md` / `logo-lite-logic.mdc` > BMAD çıktıları |
| Paket | Satılan ürün B2C + pazaryeri; ERP **Basic** (stok, müşteri, tedarikçi, kasa, banka, havale, masraf, cari ekstre). **Lite** ayrı üründür; `docs/LITE-BACKLOG.md` dosyasında bekler, bu projede yapılmaz |
| Ekranlar | Ölü link, "Yakında" sayfası, boş rota yok. Menüye ekran yalnız teslim edildiğinde eklenir |
| Fatura | Ayrı fatura ekranı açılmaz; mal kabul ve kanal satışı içinde, e-arşiv havuzuna bağlı ele alınır |
| Kapsam dışı | B2B bayi portalı, bayi fiyatı, bayi sipariş/limit akışı, yazar kasa/POS, döviz/kur farkı, çek/senet, teminat, ÖTV, tevkifat, konaklama, seri/lot, alternatif birim/birim çevrimi, ithalat/ihracat, fason, konsinye |

## 2. Yürütme protokolü

| Adım | Kural |
|---|---|
| Plan | Kod değiştirmeden önce en fazla 20 satırlık **Etki ve Değişiklik Planı** (kabul kriterleri + dosyalar + migration özeti); onay bekle |
| Dilim | 1: Domain + EF + Migration → 2: Application + Endpoint + Functional test → 3: Frontend (`*Api.ts` + ekran) |
| Okuma | Yalnızca görevle ilgili dosyalar. `bin/`, `obj/`, `node_modules/`, `web-api-client.ts`, `wwwroot/openapi/`, migration içerikleri okunmaz |
| Kod analizi | C# ve TypeScript sembol/referans taramalarında ham dosya okumak yerine önce `serena` MCP araçları kullanılır |
| Kütüphane dokümanı | .NET 10, EF Core, React 19 ve CoreUI API'lerinden emin olunmadığında tahmin yürütülmez; `context7` ile güncel doküman kontrol edilir |
| Çıktı | Giriş/kapanış cümlesi yok; kararlar, değişen dosyalar, doğrulama sonucu |
| Hata döngüsü | Aynı derleme/test hatası 2 denemede çözülmezse dur; kök nedeni 2 cümleyle açıkla, alternatif öner |
| Commit | Yalnızca kullanıcı isterse; secret commit edilmez |

## 3. Teknik değişmezler

| Konu | Karar |
|---|---|
| Derleme | `TreatWarningsAsErrors=true`; 0 hata, 0 uyarı |
| Enum | Mevcut sayısal değerler kaydırılmaz; yeni değer açık sayıyla sona eklenir |
| Mapping | Manuel; AutoMapper yok |
| Yetki | Her ERP command/query ve endpoint rol taşır: `Administrator`, `StockClerk`, `Finance`, `B2CManager` |
| Stok hareketi | Tek `StockDocument` / `StockDocumentLine` + `DocumentPostingRules`; belge tipi başına tablo veya form açılmaz |
| Üretilen dosyalar | `web-api-client.ts` ve `wwwroot/openapi/v1.json` elle düzenlenmez |
| Frontend | Strict TS, `features/<modül>/api/*Api.ts` + `httpClient.ts`, `any` yok, tek sayfa şablonu `ErpListView` |

## 4. Yerel çalıştırma (geliştirme)

Docker ve AppHost (Aspire) geliştirmede **kullanılmaz**; denenmez. İki süreç ayrı başlatılır:

| Süreç | Komut | Adres |
|---|---|---|
| API | `dotnet run --project src/Web --launch-profile http` | `http://localhost:5106` (yerel SQL Server `BATUHANSAHIN`, `TaskoDb`; kimlik bilgisi User Secrets `ConnectionStrings:TaskoDb`, repoda parola yok) |
| Frontend | `src/Web/ClientApp` içinde `npm start` | `http://localhost:5188/panel` (Vite, `/api` → `:5106`) |

## 5. Doğrulama

| Değişen | Komut |
|---|---|
| Backend | `dotnet build` + ilgili `dotnet test --filter ...` (Functional testler SQLite, Docker gerekmez) |
| Frontend | `npx tsc --noEmit` + `npm run build` |
| Kural dosyası | `CLAUDE.md` < 100 satır; kapsam dışı terimler yalnızca "Kapsam dışı" satırlarında |
