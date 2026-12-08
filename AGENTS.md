<!-- bmad:context -->
<!-- Verified 2026-11-18 against 07d191a. Managed by bmad-project-context; edits inside this block are replaced on refresh. Keep anything you want preserved outside the markers. -->

## Tasko

Hediye/pazaryeri odaklı Lite ERP. .NET 10 Clean Architecture + Aspire + React/Vite. Ürün/kapsam: `.cursor/rules/`. Planlama: `_bmad-output/`; bilgi: `docs/`.

## Policy

- Domain/kapsam `.cursor/rules/logo-lite-logic.mdc`, `cleanup-and-scope.mdc`, `golden-slice.mdc` ile çelişme; 14 çekirdek dışı ekran/alan ekleme.
- Yeni stok fişi için yeni tablo/aggregate/form açma — `StockDocument` + `DocumentPostingRules` + mevcut stok giriş sayfaları.
- Commit yalnızca kullanıcı istediğinde; secret commit etme.
- `web-api-client.ts` ve `wwwroot/openapi/v1.json` elle kalıcı patch etme — NSwag / Web OpenAPI üretimi; feature `*Api.ts` tercih et.
- B2C izole tabloları (`B2CProductListings`, `B2CCategorySettings`, `B2CIntegrationConfigs`, `B2CIntegrationLogs`) üzerinden çalışır; vitrin (`/`), müşteri hesabı (`/hesabim/...`) ve `/panel` ERP kimlik doğrulaması birbirinden tamamen izoledir.

## Where things are

- Stok dilimi: `DocumentPostingRules.cs`, `StockDocument.cs`, `CreateStockEntry`/`PostStockEntry`, `StockEntries.cs`.
- UI (canlı): `features/inventory/GoodsReceiptPage.tsx` (+ Waste/Return/Transfer/Count); rota `app/router.tsx`; menü `app/navigation.ts`. `/stok/manuel-giris` → `/stok/mal-kabul`.
- Yeni API: `src/Web/Endpoints/` + `IEndpointGroup` (Controller yok); iş mantığı Application’da.
- Panel path: `panelPath()` → `/panel/...`; vitrin `/`; B2B `/bayi`.
- B2C katalog/ops: `B2CIsolatedStore` + listing/category/config tabloları; görünüm metinleri `Company` üzerinde.
- B2C ürün/kategori toplu işlemleri ve sistem parametreleri `features/b2c-admin/` altından yönetilir.

## Running and verifying

- Solution `Tasko.slnx` (`.sln` yok). SDK `global.json` 10.0.201; TFM `net10.0`.
- Aspire: `dotnet run --project src/AppHost` — SQL container + dashboard; Docker gerekir. Sadece API: `--project src/Web --launch-profile http` → `:5106` (HTTPS `:7009`); lokal `TaskoDb` named instance `appsettings.json`.
- UI: `ClientApp` → `npm start` → Vite `:5188` (proxy `:5106`). Yeni UI için `:5188/panel/...`; stale `wwwroot` / eski `44447` portunu varsayma.
- API functional: `dotnet test tests/Application.FunctionalTests` — `SqliteApiFactory`, Docker yok. Tüm suite `dotnet test` Acceptance/AppHost/Playwright’ı da çalıştırır → Docker gerekir.
- Migration: `dotnet ef migrations add <Name> --project src/Infrastructure --startup-project src/Web --output-dir Data/Migrations`; update aynı project/startup (+ `ASPNETCORE_ENVIRONMENT=Development`).

## Conventions that differ from defaults

- Belge koduna `MG-` önek gömme — hareket serisi kullan.
- Fatura/tahsilatı stok satırı yapma — `CurrentAccountLedgerEntry`.
- `StockDocumentType`’a yalnızca yeni sayı ekle; eskileri değiştirme.
- Sayfa/Playwright senaryosu başına fiş tipi testi yazma — posting unit + API yeter.
- Varyant: ayrı kart + `ParentProductId`; fiyat: `ProductChannelPrice`.

## Known pitfalls

- Migration uygulanmadan Company sorguları `Invalid column` ile düşer.
- Vite açık, API kapalıysa panel “istek başarısız”; proxy `5106`.
- `golden-slice.mdc` hâlâ `StockEntryPage.jsx` / `menu.js` diye yazar — canlı yollar yukarıdaki UI satırı.
- `ClientApp/README.md` eski HTTPS port (`44447`) yazabilir — kaynak `vite.config.ts`.
- Repo’da CI workflow yok; doğrulama lokal komutlarla.

<!-- /bmad:context -->
