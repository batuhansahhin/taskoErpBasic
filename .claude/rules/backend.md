---
paths:
  - "src/**/*.cs"
  - "src/**/*.csproj"
  - "tests/**"
---

# Backend kuralları (.NET 10)

## Katman sınırları

| Katman | İçerir | Yasak |
|---|---|---|
| Domain | Entity, enum, domain kuralı (`Inventory/DocumentPostingRules`, `StockCardCodes`, `PartyCodes`) | Başka projeye referans |
| Application | MediatR command/query, FluentValidation, arayüzler, manuel mapping | EF/HTTP somut tipleri, AutoMapper, başka handler'ı doğrudan enjekte etmek (`ISender` kullan) |
| Infrastructure | `ApplicationDbContext`, EF konfigürasyonları, migration, harici entegrasyon | İş kuralı |
| Web | `Endpoints/` altında `IEndpointGroup` Minimal API | Controller, iş kuralı, elle token ayrıştırma |

## Golden slice: stok fişi (yalnızca backend)

Manuel Giriş referanstır. Fire, sarf, devir, sayım farkı, transfer için yeni tablo, aggregate veya form açılmaz.

| Parça | Yer |
|---|---|
| Kural ve işaret | `src/Domain/Inventory/DocumentPostingRules.cs` |
| Belge | `src/Domain/Entities/StockDocument.cs` (`CreateDraft`, `AddLine`, `Post`) |
| Oluşturma / işleme | `Application/Inventory/StockEntries/Commands/CreateStockEntry`, `PostStockEntry` |
| Liste | `Application/Inventory/StockEntries/Queries/GetStockEntries` |
| Uç | `src/Web/Endpoints/StockEntries.cs` → `/api/StockEntries?documentType=` |

Yeni stok fişi tipi:
1. `StockDocumentType` sonuna açık sayıyla değer ekle (2 boş bırakılmıştır; eski sayı değişmez).
2. `DocumentPostingRules` içine stok işaretini yaz: giriş +1, çıkış -1. Manuel giriş/çıkış cari bayrağı false (muhasebeleşmez).
3. Belge numarası hareket serisinden gelir; koda `MG-` gibi önek gömülmez.

- Cari üreten belge (fatura, tahsilat) stok fişine satır eklenerek yapılmaz; cari `CustomerLedgerEntry` / `SupplierLedgerEntry` defterine ayrı yazılır. Stok fişi cari üretirse `Post` hata verir.
- Her belgede `CompanyId` vardır. Taslak deftere yazmaz; `Post` `StockLedgerEntry` ve `StockBalance` (`RowVersion`) günceller.
- Satış ve çıkış satırındaki birim maliyet anlık kopyası ve pazaryeri stok kuyruğu bozulmaz.

## Değişmezler

| Konu | Kural |
|---|---|
| Derleme | `TreatWarningsAsErrors=true`; 0 hata, 0 uyarı |
| Enum | `StockDocumentType`, `SalesChannelGroup` vb. sayısal değerler kaydırılmaz; yeni değer açık sayıyla sona |
| Yetki | Her request `[Authorize(Roles = ...)]` taşır; rolsüz `[Authorize]` yeni kodda yasak. Endpoint grubu da rol/policy ile korunur |
| Roller | `Administrator` (hepsi), `StockClerk` (stok, depo, sayım), `Finance` (cari, banka/kasa, masraf, e-arşiv), `B2CManager` (vitrin, B2B, pazaryeri) |
| Portal | Vitrin ve bayi kimliği panel kimliğinden izoledir; anonim uç yalnızca vitrin/bayi giriş ve katalog okuma için |
| Para | Tutarlar TL; yeni para birimi alanı eklenmez |
| Mapping | Manuel |

## Test

- Sayfa başına test yazılmaz. Yeni tipin testi stok miktarını ve cari satır sayısını doğrular.
- Birim: `tests/Domain.UnitTests/Inventory/ManualStockEntryPostingTests.cs`
- API: `tests/Application.FunctionalTests/Inventory/StockEntryApiTests.cs` (SQLite; Docker gerekmez)
- Yeni command/query için en az bir yanlış rol → 403 testi.
- Doğrulama: `dotnet build` + ilgili `dotnet test --filter ...`
