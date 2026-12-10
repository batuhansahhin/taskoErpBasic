# Yayın adımları — Tasko ERP Basic v1.0 (Sprint 10.4)

## Yayın öncesi kapı

| | Kontrol | Komut / yer |
|---|---|---|
| [ ] | Derleme 0 hata, 0 uyarı | `dotnet build` |
| [ ] | Tüm testler geçti | `dotnet test` (Domain, Application, Functional) |
| [ ] | Performans ölçümü hedefte | `dotnet test tests/Application.FunctionalTests --filter "TestCategory=Performance"` → `docs/PERFORMANS-v1.0.md` |
| [ ] | Frontend tip kontrolü ve paket | `npx tsc --noEmit`, `npm run build` (`src/Web/ClientApp`) |
| [ ] | Kabul tutanağı imzalı | `docs/KABUL-TESTI-v1.0.md` |
| [ ] | Göç doğrulama sıfır fark (canlı firma) | `Göç Doğrulama` ekranı, `docs/VERI-GOCU.md` |

## Ortam ve gizli bilgiler

- Bağlantı dizesi, PayTR, pazaryeri ve e-arşiv anahtarları yalnız ortam değişkeni / gizli depoda tutulur; repoda parola yoktur.
- Yönetici hesabı `Seed:AdminEmail` / `Seed:AdminPassword` ile verilir; ilk girişte parola değiştirilir (`Seed:RequireAdminPasswordChange=true`).
- `PayTR:AllowDemoPayments` ve e-arşiv demo numarası canlıda kapalıdır.
- Deneme Siparişi (pazaryeri simülatörü) yalnız Development ortamında görünür.

## Adımlar

1. Canlı veritabanının yedeğini al.
2. Uygulamayı yayın derlemesiyle yayımla (`dotnet publish src/Web -c Release`); migration'lar açılışta uygulanır.
3. Uygulama açıldıktan sonra `/panel` girişini, Ana Sayfa'yı ve `Kurulum` ekranını kontrol et.
4. Göç yapıldıysa `Göç Doğrulama` iç kontrollerini çalıştır.
5. Sürümü etiketle (`v1.0.0`) ve yayın notunu (aşağıdaki özet) paylaş.

## Geri dönüş

- Yayın sonrası kritik hata: bir önceki paket yeniden yayımlanır, yedek geri yüklenir. Migration geri alınmaz; yedekten dönülür.

## v1.0 kapsamı (yayın notu özeti)

Stok (devir, manuel giriş, sayım, iade), cari (müşteri, tedarikçi, ekstre), kasa/banka ve finans fişleri, masraf ve masraf iadesi, mağaza satışı, B2C vitrin ve PayTR ödeme, pazaryeri siparişi/stok senkronu/kesinti/hakediş, e-arşiv fatura havuzu (kesme ve iptal), raporlar, kurulum sihirbazı ve göç doğrulama. Kapsam dışı: `CLAUDE.md` "Kapsam dışı" satırı.
