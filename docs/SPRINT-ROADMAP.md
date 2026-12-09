# Tasko ERP — Ana Sprint Yol Haritası (ERP + B2B + B2C, 3'ü 1 Arada)

Esas: `CLAUDE.md`, `.claude/rules/backend.md`, `.claude/rules/frontend.md`, `.claude/rules/erp-po.md`.
Kapsam kilidi: yalnızca TL. POS/yazar kasa, çek/senet, döviz/kur, ÖTV/konaklama/tevkifat, seri/lot, alternatif birim yoktur.
Varsayım: ayrı fatura ekranı açılmaz; alış belgesi mal kabul içinde, satış belgesi kanal satışı içinde ele alınır ve e-arşiv havuzuna bağlanır.

## Ürün paketleri

Satılan ürün B2B + B2C + pazaryeri kanal katmanıdır. Bu roadmap **Basic** ERP'yi kurar: kanalları besleyen ve tahsilatı kayda alan çekirdek (stok, müşteri, tedarikçi, kasa, banka, havale, masraf, cari ekstre). **Lite** daha derin muhasebe işlevleri olan ayrı bir üründür; görevleri sondaki "Lite (ayrı ürün)" bölümünde bekler ve bu roadmap'te yapılmaz. Kanal katmanı yalnızca Tasko Basic ile çalışır; dış ERP bağlantısı ayrı ürün kararıdır.

| Paket | Entegrasyon varlıkları (B2B/B2C entegrasyon listesine göre) |
|---|---|
| Basic | İşyeri, Depo, Müşteri, Müşteri Adresi, Ülke/İl/İlçe, Malzeme (varyant = `ParentProductId` ile ayrı barkodlu kart), Malzeme Barkodları, Malzeme Resmi, Kategori (+ resim, ürün ve alt kategori ilişkisi), Stok Miktarı, Malzeme Fiyatı (stok kartında alış, satış ve bayi fiyatı; fiyat listesi yok), Hizmet Kartı (satılan hizmet, stoksuz), Müşteri Risk Bilgileri, Sipariş Başlık/Detay, ERP Siparişleri, Ödeme Yöntemi (+ müşteri ilişkisi), Teslimat Şekli, Taşıyıcı Firma, Kasa, Banka Kartları/Hesapları, Masraf Kartı, Cari Hesap Ekstresi (+ detay), Fatura Listesi (ödeme, iade), Kullanıcılar, Kampanya (B2C) |
| Lite | Ticari İşlem Grubu, Fiyat Tipi, Müşteri Fiyat Grubu, Satış Temsilcisi ve ilişkileri, Malzeme Özellik Setleri, Özel Kodlar, Bölüm, Şube, Bölge, Proje, Bağlantı/Koşul ve ilişkileri, Talep, Borç Kapama, Malzeme Bileşen, Alternatif Ürün, Müşteri–Ambar ilişkisi, Uygun Olmayan Teslim Tarihleri, Müşteri Fırsat Ürünler, İndirim Kartı, Ödeme Planı / Geri Ödeme Planları |
| Kapsam dışı | Döviz, Döviz Kurları, Sipariş Kur Parametreleri, Birim Setleri, Malzeme Birim Çevrimi, Seri/Lot, Asorti, Karma Koli, Müşteri DBS Limitleri, çeviriler |

İşaretleme: `[ ]` bekliyor, `[x]` tamamlandı, `[L]` Lite ürününe taşındı (numara korunur). Her görev dikey dilim sırasına uyar (Domain + Migration → Application + Endpoint + Functional test → Frontend). Her sprint sonunda doğrulama: backend `dotnet build` + ilgili `dotnet test`, frontend `npx tsc --noEmit` + `npm run build`.

| Sprint | Ad | Bağımlılık |
|---|---|---|
| 1 | Kural, Güvenlik ve RBAC Temeli | — |
| 2 | Mimari Temizlik ve Veri Hijyeni | S1 |
| 3 | Frontend Clean Code ve Sabit UI Standardı | S1 (S2 ile paralel olabilir) |
| 4 | Stok ve Tanım Çekirdeği | S2, S3 |
| 5 | Basic Çekirdek — Gözlükçü Akışı: Sadeleştirme, Kart Fiyatı, Kasa/Banka, Finans Fişi, Mağaza Satışı | S2, S3, S4.1 |
| 6 | Finans Çekirdeği II — Cari Ekstre ve Alış Akışı | S5 |
| 7 | 3'ü 1 Arada Kanal Akışı ve Ödeme (PayTR) | S2, S5, S6 |
| 8 | Pazaryeri Mutabakatı, İade ve e-Arşiv | S7 |
| 9 | Test, Performans ve Canlıya Geçiş | S1–S8 |

---

## Sprint 1 — Kural, Güvenlik ve RBAC Temeli

**Hedef:** Kurallar tek kaynakta; her ERP ucu rol ile, her portal ucu kendi kimliğiyle korunur; bilinen güvenlik açıkları kapanır.
**Bağımlılık:** Yok.

| | No | Görev | Katman | Kabul kriteri |
|---|---|---|---|---|
| [x] | 1.1 | Kural senkronizasyonu: `CLAUDE.md` karar tablosu, path-scoped `.claude/rules/*`, `.claudeignore` + `permissions.deny`, `.cursor/rules` senkronu, yerel çalıştırma notu, sabit sayfa şablonu | Doküman | `CLAUDE.md` < 100 satır; kapsam dışı terimler yalnızca "Kapsam dışı" satırlarında |
| [x] | 1.2 | Rol × modül yetki matrisi (`docs/` altında): Administrator, StockClerk, Finance, B2CManager × Stok, Tanım, Cari, Banka/Kasa, Masraf, Rapor, Pazaryeri, B2C, B2B, Ayarlar | Doküman | Her command/query matriste bir satıra eşlenir; onaylanır |
| [x] | 1.3 | Application RBAC: tüm rolsüz `[Authorize]` → `[Authorize(Roles = ...)]` (matrise göre) | Backend | Rolsüz `[Authorize]` sayısı 0; modül başına "yanlış rol → 403" functional testi yeşil |
| [x] | 1.4 | Endpoint RBAC: endpoint grupları rol policy'leri ile korunur; `MockMarketplaces` yalnızca Development | Backend | Policy'siz `RequireAuthorization()` kalmaz; anonim uçlar listesi dokümante ve testli |
| [x] | 1.5 | Portal güvenliği: bayi ve B2C müşteri kimliği pipeline'a (`IUser` + portal attribute); endpoint içinde elle `Bearer` ayrıştırma kalkar | Backend | Anonim B2B sipariş 401; başka bayinin hesabına erişim 403; testli |
| [x] | 1.6 | B2C entegrasyon API anahtarı hash'lenir (salt + SHA-256), sabit zamanlı karşılaştırma; anahtar yalnızca oluşturulurken bir kez gösterilir | Fullstack | DB'de düz metin anahtar yok; mevcut anahtarlar migration ile hash'lenir veya yeniden üretilir |
| [x] | 1.7 | CORS sıkılaştırması: ortam bazlı izinli origin listesi; `AllowAnyOrigin` yok | Backend | Tanımsız origin'den istek reddedilir; Development'ta `:5188` çalışır |
| [x] | 1.8 | Ham SQL riski: `FromSqlRaw` / `ExecuteSqlRaw` / string birleştirmeli sorgular tespit edilip LINQ veya parametreli sorguya çevrilir (B2C entegrasyon sorgu önizlemesi dahil) | Backend | Kodda interpolasyonlu ham SQL yok; enjeksiyon denemesi testi yeşil |
| [x] | 1.9 | Gizli bilgi hijyeni: bağlantı dizesi parolası `appsettings.json`'dan çıkar → User Secrets / ortam değişkeni; pazaryeri, e-arşiv ve bayi kimlik bilgileri şifreli saklanır | Backend | Repoda parola veya anahtar yok; secret taraması temiz |

## Sprint 2 — Mimari Temizlik ve Veri Hijyeni

**Hedef:** Clean Architecture sınırları temiz; stok tek yoldan işlenir; sistem fiilen TL-only; EF modeli migration ile birebir.
**Bağımlılık:** S1.

| | No | Görev | Katman | Kabul kriteri |
|---|---|---|---|---|
| [x] | 2.1 | `StockPostingService` (Application): `PostStockEntry`, `PlaceB2BOrder`, `MarketplaceFulfillment`, sayım ve iade tek servisten işlenir | Backend | `StockBalanceBook.ApplyAsync` yalnızca servisten çağrılır; stok miktarı + cari satır testleri yeşil |
| [x] | 2.2 | Cari yazımı tekilleştirme: `CustomerLedgerEntry` / `SupplierLedgerEntry` yalnızca bir cari kayıt servisi üzerinden | Backend | Handler'larda doğrudan `new CustomerLedgerEntry` kalmaz |
| [x] | 2.3 | Handler bağımlılığı: başka handler'ı doğrudan enjekte eden yerler (örn. `CheckoutStorefront` → `IngestMarketplaceOrder`) `ISender` veya paylaşılan servise geçer | Backend | `IRequestHandler<...>` constructor enjeksiyonu 0 |
| [x] | 2.4 | Döviz kalıntıları: `PriceList`, `StockCardPrice`, `StockPriceCurrencies` para birimi alanları kaldırılır (migration) | Backend | Domain/Application'da para birimi alanı yok; fiyat ekranları TL |
| [x] | 2.5 | EF/DB hijyeni: `PendingModelChangesWarning` giderilir; model ile snapshot eşitlenir; eksik index ve FK'ler (CompanyId, belge no tekilliği) eklenir | Backend | `dotnet ef migrations has-pending-model-changes` temiz; uyarı bastırılmadan başlar |
| [x] | 2.6 | Çok firmalı izolasyon: tüm sorgular `CompanyScope` ile filtrelenir (global query filter veya zorunlu yardımcı) | Backend | Başka firmanın kaydına erişim testi 404 |
| [x] | 2.7 | Kapsam dışı yapı taraması: kullanılmayan entity/tablo (POS kalıntısı, gün sonu kasa kapanışının finans çekirdeğine göre konumu) karara bağlanır ve temizlenir | Backend | Kapsam kararı dokümante; ölü kod yok; 0 uyarı |

### Sprint 2 kapsam kararları (2.6 / 2.7)

| Konu | Karar |
|---|---|
| Firma modeli | Kurulum (veritabanı) başına tek firma. `CompanyScope` tek `Company` kaydı bekler; ikinci firma eklenemez. Çok firmalılık (kullanıcı–firma bağı, global query filter) ayrı ürün kararıdır, bu roadmap'te yoktur |
| Gün sonu kasa kapanışı | 5.0 ile kaldırıldı (ekran, uç, tablo). Nakit takibi kasa kartı hareket ve bakiye listesinden yapılır (5.8) |
| Kampanya kanalı | `PosOnly` (2) emekli; değer boş bırakıldı. Eski kayıtlar pasif B2C kampanyasına çevrildi. Kapsam: `B2COnly`, `All` |
| Pazaryeri stopajı | `NetProfitCalculator.Withholding` e-ticaret stopajıdır (pazaryeri kesintisi), kapsam dışı tevkifat değildir; korunur |

## Sprint 3 — Frontend Clean Code ve Sabit UI Standardı

**Hedef:** Panel tamamen strict TS ve tek sayfa şablonunda; tema tutarlı.
**Bağımlılık:** S1 (S2 ile paralel yürüyebilir).

| | No | Görev | Katman | Kabul kriteri |
|---|---|---|---|---|
| [x] | 3.1 | Tüm `.jsx` / `.js` (App, main, NavMenu, SideMenu, ThemeContext, ThemeToggle, AuthContext, ProtectedRoute, MarketplaceMockConsole, code128, netProfit) strict TS'e çevrilir | Frontend | `src` altında `.jsx`/`.js` sayısı 0 |
| [x] | 3.2 | `any` temizliği (GoodsReceipt, financeApi, inventoryApi, marketplaceApi vb.) | Frontend | `any` sayısı 0; `noImplicitAny` ve `strict` açık |
| [x] | 3.3 | `web-api-client` bağımlılığı kalkar (AuthContext → `authApi.ts`); sayfalardaki doğrudan `fetch` → `*Api.ts` | Frontend | `web-api-client` import sayısı 0; sayfalarda `fetch` yok |
| [x] | 3.4 | `Depolar` ekranı sabit şablona: satır içi `Kod / Ad / Ekle` formu kalkar, `+ Yeni Depo` çekmecesi, satırda `...` menüsü | Frontend | Stok Kartları Listesi ile görsel ve davranış eşitliği |
| [x] | 3.5 | Kalan tüm `/panel` listeleri (kategori, fiyat listesi, kanal fiyatları, cari kartlar, pazaryeri, B2C yönetim, raporlar, kullanıcılar, ayarlar) `ErpListView` + `ErpFilterColumnDrawer` + `ErpRowActions` + `ErpPaginationBar` standardına | Frontend | `/panel` altında `ErpListView` kullanmayan liste sayfası 0; dağınık Düzenle/çöp butonu 0 |
| [x] | 3.6 | Form standardı (`ErpFormShell` + `formDisplayMode: 'page' | 'drawer'`): Faz 1 altyapı, Faz 2 (`Depolar`, `Kategoriler`, `GoodsReceiptPage`), **Faz 3** kalan tüm `/panel` form/kart ekranları (`StockCardsPage` özel 5 sekmesiyle, `StockCountPage`, `TransferStockPage`, `WasteEntryPage`, `ReturnProcessingPage`, `StaffUsersPage` vb.); tüm input/select `size="sm"`, dosya alanı `CFormInput type="file" size="sm"`, tekil alt aksiyon barı | Frontend | Tüm `/panel` formları `ErpFormShell` ile hem Tam Sayfa hem Yandan Panel modunda açılır |
| [x] | 3.7 | Light/Dark tema tutarlılığı: renkler CoreUI token'larından; sabit hex kalmaz; tüm panel ve vitrin ekranları iki temada denetlenir | Frontend | Kontrast denetimi (WCAG AA) geçer; temada okunmayan bileşen yok |
| [x] | 3.8 | Ortak durum: favoriler, kolon tercihleri, filtreler tek `localStorage` yardımcısıyla (sürümlü anahtar) | Frontend | Eski anahtarlar migrate edilir; sayfa yenilemede tercihler korunur |

## Sprint 4 — Stok ve Tanım Çekirdeği

**Hedef:** Kart, kategori, seri ve stok fişleri lansman kurallarıyla (`erp-po.md` §1–4) çalışır.
**Bağımlılık:** S2, S3.

| | No | Görev | Katman | Kabul kriteri |
|---|---|---|---|---|
| [x] | 4.1 | Hiyerarşik kategori (ana → alt), varsayılan `000-Kategorisiz Kartlar`; kategori ön değerleri forma gelir. Kategori ağacı ve resminin vitrin/bayi kataloğuna beslenmesi 7.12'de. Ön değer mirası Lite (4.1-L), mevcut davranış korunur | Fullstack | Kart kategori seçer, kod kategoriden türer; testli |
| [x] | 4.2 | Kart kodu üretimi: stok `<kategori>-0001`; kodsuz kartlar `0000000001`, ilk kod değiştirilebilir, sonrakiler +1 | Fullstack | Eşzamanlı oluşturmada çakışma yok (concurrency testi) |
| [x] | 4.3 | Hareket görmüş kartta kilit: kart tipi değişmez, kart silinmez; bağlı belgeler silinince kilit açılır | Fullstack | Kilitli kartta değişiklik 409/validation hatası; UI alanı pasif |
| [L] | 4.4 | Hareket serileri ekranı: Grup + Tip + Alt tür, varsayılan seri, son numara; belge no seri içinde tekil, önek gömülmez | Fullstack | Tüm stok fişleri numarayı seriden alır; tekillik DB index'i ile korunur |
| [x] | 4.5 | Firma çalışma bilgileri: KDV dahil/hariç fiyat ön değeri (`Company.PricesExcludeVat`, Firma Tanımları); negatif stok Basic'te her zaman kapalı (ayar yok). Hassasiyet 0–5 ve tarih aralıklı maliyet yöntemi Lite (4.5-L) | Fullstack | Eksiye düşüren çıkış reddedilir; KDV ön değeri saklanır ve 403 testli. Belge satırına bağlanması 6.7 mal kabulde |
| [x] | 4.6 | Sayım sonuç fişi: fark → giriş/çıkış; giriş envanter maliyetiyle. Sayım kilidi Lite (4.6-L) | Backend | Fark kadar giriş/çıkış satırı üretilir; stok miktarı testli |
| [x] | 4.7 | Devir girişi Excel aktarımı ve depo transferi (kaynak depo azalır, hedef depo artar); ilk firmada Merkez Depo. Bölüm bazlı transfer Lite (4.7-L) | Fullstack | Hatalı Excel satırı raporlanır, geçerliler işlenmez (tümü ya da hiçbiri) |
| [x] | 4.8 | ~~Satış fiyat listesi~~ — 5.2 ile kaldırıldı: fiyat stok kartındadır (alış, satış, bayi). Fiyat listeleri Lite'a geçti (4.8-L) | Fullstack | 5.2'ye bakınız |
| [ ] | 4.9 | Hizmet kartları Basic'e alındı; 5.3 olarak yapılır | Fullstack | 5.3'e bakınız |
| [x] | 4.10 | Stok kartı sekmeleri: alış/satış fiyatı, ürün resimleri ve barkodlar; `Kaydet` / `Kaydet ve Devam Et`. Temin yeri / satış yeri Lite (4.10-L) | Frontend | Sabit şablona uygun; sekme geçişi testli |
| [x] | 4.11 | Müşteri/tedarikçi kartı tamamlama (Logo Cloud Lite kart yapısı, TL tek para birimi): kategori `120.01` / `320.01`, cari tipi Şirket (VKN 10 hane) / Kişi (TCKN 11 hane, ad + soyad), vergi dairesi, ünvan, faturada kullanılır, online mutabakat, e-fatura / e-irsaliye mükellefi; adresler (tip başına bir birincil, belgeye otomatik gelir; ülke, il, ilçe, mahalle, cadde, dış/iç kapı, serbest adres, posta kodu); iletişim listesi (cep, telefon, e-posta); yetkili kişiler; çalışma koşulları (vade gün, ödeme şekli, cari iskonto, satış/alış fiyat listesi); banka bilgileri (IBAN); bilgi notları. Kart sekmeleri `ErpFormShell` özel sekmeleriyle | Fullstack | Kart ekranı `ErpFormShell`; VKN/TCKN cari tipine göre zorunlu ve formatı doğrulanır; birincil adres mal kabul ve satış belgesine gelir |
| [x] | 4.12 | Cari kart Excel aktarımı (`Müşteri Kartı Aktarım Şablonu` kolonları): Kod, Kategori, Ad, Ünvan, Ad, Soyad, Para Birimi (yalnız `TRY` kabul), Müşteri Tipi, Vergi Dairesi (ilk kelimeyle eşleşir), VKN, TC Kimlik No, Online Mutabakat, Faturada Kullanılır, Adres Tipi (yalnız Fatura Adresi), Ülke, İl, İlçe, Mahalle/Semt, Cadde/Sokak, Dış Kapı No, İç Kapı No, Serbest Adres, Posta Kodu, Temel İletişim Tipi + Bilgisi, Vade Gün, Yetkili Kişi, E-Fatura, E-İrsaliye. Listede `Excel'den Aktar` + `Şablonu İndir`; tedarikçi için aynı şablon | Fullstack | Satır numaralı hata raporu; tümü ya da hiçbiri; boş kod `0000000001` serisinden; Evet/Hayır ve Şirket/Kişi dışı değer reddedilir; functional testli |

## Sprint 5 — Basic Çekirdek: Gözlükçü Akışı

**Hedef:** Tek mağazalı bir perakendeci (örnek: gözlükçü) baştan sona çalışabilir. Şirket kredi kartıyla tedarikçiden mal alır, malı Manuel Giriş ile girer, ödemeyi kart kasasından yapar, kart borcunu bankadan kapatır, mağazada satar. Web sitesi ve pazaryeri satışının ödeme tarafı Sprint 7'dedir.

| Senaryo adımı | Görev |
|---|---|
| Yapı Kredi şirket kartını kasa kartı olarak açar | 5.1 |
| Tedarikçiden mal alır, Manuel Giriş ile girer (tedarikçi borcu oluşur, alış fiyatı karttan) | mevcut + 5.2 |
| Mal bedelini şirket kartıyla öder (Tediye: kart kasası → tedarikçi) | 5.5 |
| Kart borcunu bankadan kapatır (Virman / Gönderilen Havale) | 5.4 + 5.5 |
| Mağazada ürün ve hizmet satar (nakit, kart, veresiye) | 5.3 + 5.7 |
| İnternet sitesinde ve pazaryerinde satar | Sprint 7–8 |

Finans dokümanının Basic ayrımı:

| Doküman | Basic | Lite | Kapsam dışı |
|---|---|---|---|
| 6.1.1–2 Müşteri / Tedarikçi | 4.11 hazır; kart `...` kısayolları 5.8 | Mükellef sorgulama, Ek Bilgiler (Mersis, URN), Cari Bakiye Kapama | Cari işlem para birimi, Teminat, Çek/Senet raporu |
| 6.1.3 Kasa | Nakit, Şirket Kredi Kartı | Kasa sorumluları | Kredi Kartı (POS) kasası, Teminat kasası |
| 6.1.4 Banka | Vadesiz, IBAN tekil, E-Belge | Vadeli, Kredi, web sitesi, banka temsilcisi | SWIFT, İhracat |
| 6.1.5 Çek/Senet kasa | — | — | Tümü |
| 6.1.6 Gelir/Gider | Masraf kartı: gider çalışır, alış KDV | Gelir çalışır, gider analizi, satış KDV, gelir tablosu alanı, bütçe | Oranlar (tevkifat, konaklama) |
| 6.2 Hareketler | Tahsilat, Tediye, Gelen/Gönderilen Havale, Virman, Masraf Fişi, Cari Devir | Alacak/Borç Dekontu, Cari Hareket Fişi, KDV'li Tediye | Kur farkı dekontları, Kredi Kartı Giriş/Tahsilat (POS) |

Kart tahsilatı (vitrin) PayTR ile doğrudan bankaya düşer (7.4); POS kasası bu yüzden yoktur.
**Bağımlılık:** S2, S3, S4.1.

| | No | Görev | Katman | Kabul kriteri |
|---|---|---|---|---|
| [ ] | 5.0 | Sadeleştirme: Günü Kapat kaldırılır (ekran, menü, uç, kod, `CashCloses` tablosu). Stok Hareketleri menüsünde yalnız Devir Girişi ve Manuel Giriş kalır; Manuel Çıkış, Fire, Sayım ve Depo Transferi menü ve rotadan çıkar (eski adresler Manuel Giriş'e yönlenir, arka plan kodu kalır) | Fullstack | Menüde ölü link yok; testler yeşil |
| [x] | 5.1 | Kasa kartı: kasa tipi Nakit / Şirket Kredi Kartı (zorunlu seçim), kategori `100.01`, kod `0000000001` serisinden, yalnız TL; liste ve form sabit şablonda | Fullstack | Hareket görmüş kasanın tipi değişmez ve kasa silinmez; bağlı fişler silinince kilit açılır (gerçek hareket testi 5.5) |
| [ ] | 5.2 | Fiyat stok kartında: Alış Fiyatı, Satış Fiyatı (mağaza ve web sitesi), Bayi Fiyatı. Fiyat listeleri kaldırılır (menü, ekran, uç, tablolar, cari karttaki liste alanları); bayi fiyatı karttan; pazaryeri fiyatı "Fiyatlar ve Kâr"da kalır, boşsa kart satış fiyatı. Mevcut mağaza kanal fiyatı karta taşınır | Fullstack | Manuel Giriş'te alış fiyatı, vitrinde ve bayide satış/bayi fiyatı karttan gelir; testli |
| [ ] | 5.3 | Hizmet kartları: stok kartı yapısında yeni tip `Service = 5` (örn. göz muayenesi, cam montajı); stok ve maliyet tutulmaz, fiyat ve KDV taşır; Stok Yönetimi > Hizmet Kartları | Fullstack | Hizmet satılınca stok bakiyesi oluşmaz; hizmet kartı stok fişine eklenemez |
| [ ] | 5.4 | Banka kartı (mevcut `BankAccount` tablosu): hesap tipi Vadesiz, kategori `102.01`, IBAN zorunlu, `TR` + mod-97 geçerli ve firma içinde tekil, E-Belge bayrağı, hareket kilidi | Fullstack | Aynı IBAN ikinci kez kaydedilemez; hareket görmüş bankanın tipi/IBAN'ı değişmez, banka silinmez |
| [ ] | 5.5 | Tek `FinanceDocument` + `FinanceDocumentLine` + `FinancePostingRules` (stok fişi kalıbı); fiş tipleri Tahsilat, Tediye, Gelen Havale, Gönderilen Havale, Virman, Cari Devir (yönler `erp-po.md` §6) | Backend | Fiş tipi başına tablo yok; `Post` dengesiz fişi reddeder; her tipin yönü ve kasa/banka kilidi gerçek hareketle testli |
| [ ] | 5.6 | Mevcut `RecordCustomerCollection`, `RecordSupplierPayment` ve açılış bakiyesi komutları finans fişine taşınır (kasa veya banka seçilir) | Backend | Doğrudan cari yazan tahsilat/ödeme kodu kalmaz; mevcut bakiyeler değişmez |
| [ ] | 5.7 | Mağaza satışı: satış fişi (stok ve hizmet kartı satırları, fiyat karttan); ödeme Nakit → nakit kasa, Kart → banka, Veresiye → müşteri cari; stok düşer. Yazar kasa / POS cihazı entegrasyonu yok, fiş elle girilir | Fullstack | Stok, kasa/banka ve cari tek transaction'da yazılır; testli |
| [ ] | 5.8 | Finans fişleri ekranı (tek liste + tip filtresi, `+ Yeni Fiş`, `...` menüsünde İncele / İşle / Sil; cari kart kısayolları) ve kasa/banka bakiye + hareket listesi | Frontend | İşlenmiş fiş değiştirilemez; bakiye = işlenmiş hareketlerin toplamı |
| [ ] | 5.9 | Masraf kartı (`770`: kod/ad, gider çalışır, alış KDV) ve masraf fişi (başlık kasa/banka/cari alacak, detay masraf borç + KDV); kira, kargo, komisyon | Fullstack | KDV matrah ve tutarı doğru; testli |

## Sprint 6 — Finans Çekirdeği II: Cari Ekstre ve Alış Akışı

**Hedef:** Cari hesaplar ekstre ile raporlanabilir; mal kabul tedarikçi borcu üretir. Kapama ve yaşlandırma Lite'tadır (`[L]`).
**Bağımlılık:** S5.

| | No | Görev | Katman | Kabul kriteri |
|---|---|---|---|---|
| [L] | 6.1 | Cari bakiye kapama domain modeli (eşleşme kaydı: borç hareketi, alacak hareketi, tutar, tarih, tür) | Backend | Bir hareket birden çok kısmi eşleşmeye girebilir; toplam hareket tutarını aşamaz |
| [L] | 6.2 | Manuel kapama: belirli borç ↔ belirli alacak | Fullstack | Müşteri ve tedarikçi için ayrı ayrı çalışır |
| [L] | 6.3 | Otomatik FIFO kapama + kısmi kapama | Backend | Lansman örneği (10.000 + 8.000 borç; 10.000 + 5.000 alacak → 3.000 açık) testte birebir |
| [L] | 6.4 | Kapama iptali (manuel ve otomatik) | Fullstack | İptal sonrası hareketler yeniden açık görünür |
| [ ] | 6.5 | Cari ekstre (tüm hareketler, yürüyen bakiye) ve borç/alacak özet raporu; bayi portalında kendi ekstresi. Ara teslim: Cari Hareket Listesi (`/panel/finans/cari-hareketler`, iki defter tek listede) ve kart içi özet raporlar hazır. Açık/kapalı ayrımı Lite (6.5-L) | Fullstack | Ekstre bakiyesi defter toplamına eşit; Excel dışa aktarım |
| [L] | 6.6 | Yaşlandırma raporu (belge tarihi ve vade tarihi bazlı) | Fullstack | Kapama verisinden üretilir; testli |
| [ ] | 6.7 | Mal kabul → tedarikçi borcu (alış belgesi bilgisi mal kabulde: tedarikçi, belge no, KDV) | Fullstack | Post edilen mal kabul stok + tedarikçi cari üretir; ayrı fatura ekranı yok |
| [ ] | 6.8 | Cari kart tamamlama 4.11'e taşındı; burada yalnız ekstre ekranında yeni alanların (vade gün, birincil adres) kullanımı | Fullstack | Ekstrede hareketin vade tarihi vade günden üretilir |

## Sprint 7 — 3'ü 1 Arada Kanal Akışı ve Ödeme (PayTR)

**Hedef:** B2C, B2B ve pazaryeri siparişleri aynı çekirdek servislerle stok, cari ve tahsilat üretir; B2C kart ödemesi PayTR ile canlıya hazır.
**Bağımlılık:** S2, S5, S6.

| | No | Görev | Katman | Kabul kriteri |
|---|---|---|---|---|
| [ ] | 7.1 | Ortak satış akışı servisi: kanal siparişi → stok çıkışı (`StockPostingService`) + müşteri cari + tahsilat (`FinanceDocument`) | Backend | Kanala özel defter yok; üç kanal aynı servis zincirini kullanır (testli) |
| [ ] | 7.2 | B2C dual-write sadeleştirme: vitrin siparişi tek kayıt yolundan (sipariş + ERP hareketi tek transaction); izole B2C tabloları yalnızca vitrin sunumu için | Backend | Aynı sipariş için çift stok/cari yazımı yok; transaction testi |
| [ ] | 7.3 | PayTR iframe: sunucu tarafında token isteği (`merchant_oid`, sepet, tutar kuruş), vitrinde iframe; test modu ortam ayarıyla | Fullstack | Test kartıyla ödeme akışı uçtan uca çalışır; anahtarlar secret store'da |
| [ ] | 7.4 | PayTR callback: HMAC-SHA256 hash doğrulaması, idempotent işleme (aynı `merchant_oid` tek kez), yanıt `OK`; başarılı ödeme → banka tahsilatı | Backend | Geçersiz hash reddedilir; tekrar gelen callback çift kayıt üretmez (testli) |
| [ ] | 7.5 | Ödeme durumu: bekleyen/başarılı/başarısız; başarısız ödemede stok rezervasyonu serbest | Fullstack | Zaman aşımı senaryosu testli |
| [ ] | 7.6 | Havale/EFT ile B2C sipariş: onay → banka tahsilatı | Fullstack | Onaysız sipariş sevke düşmez |
| [ ] | 7.7 | B2B bayi siparişi: kanal fiyatı, veresiye → müşteri cari, risk/limit kontrolü (varsa) | Fullstack | Bayi yalnız kendi cari ekstresini görür |
| [ ] | 7.8 | Pazaryeri sipariş çekme → ortak satış akışı; stok kuyruğu (`MarketplaceStockSync`) bozulmaz | Backend | Trendyol/Hepsiburada/Çiçeksepeti mock akışı testli |
| [ ] | 7.9 | Tüm siparişler ve paketleme ekranı (pazaryeri, B2C, B2B tek havuz) | Frontend | Sabit şablon; kanal filtresi chip olarak |
| [ ] | 7.10 | Teslimat şekli ve taşıyıcı firma tanımı (B2C Vitrin & B2B Bayi yönetimi içinde); müşteriye varsayılan teslimat şekli; siparişte seçilir, paketleme ekranında görünür | Fullstack | Siparişin teslimat şekli ve taşıyıcısı paketleme listesinde filtrelenir; testli |
| [ ] | 7.11 | Ödeme yöntemi ve müşteri ilişkisi: bayi/müşteri başına izinli yöntemler (kart, havale, veresiye) | Fullstack | İzinsiz yöntemle sipariş reddedilir; testli |
| [ ] | 7.12 | Katalog beslemesi: ürün resmi, barkod, kategori ağacı ve resmi, stok miktarı ve kanal fiyatı vitrin ve bayi kataloğuna tek sorgudan gelir | Backend | Pasif veya satılamaz ürün katalogda görünmez; testli |

## Sprint 8 — Pazaryeri Mutabakatı, İade ve e-Arşiv

**Hedef:** Kanal gelirleri bankayla mutabık; iadeler onaylı akışla çekirdeğe döner; satışlar e-arşive bağlı.
**Bağımlılık:** S7.

| | No | Görev | Katman | Kabul kriteri |
|---|---|---|---|---|
| [ ] | 8.1 | Pazaryeri hak ediş kaydı: sipariş bazlı brüt, komisyon, kargo, net | Backend | Hak ediş satırı siparişe bağlı; testli |
| [ ] | 8.2 | Mutabakat: komisyon/kargo → masraf fişi, net → banka girişi; fark raporu | Fullstack | Hak ediş toplamı = banka girişi + masraflar; fark listelenir |
| [ ] | 8.3 | İade onayı (pazaryeri + B2C): talep → onay → `ReturnIn` + cari ters kayıt (+ ödeme iadesi kaydı) | Fullstack | Onaylanmamış iade stoğa girmez; ret akışı testli |
| [ ] | 8.4 | e-Arşiv havuzu: satış belgelerinden havuz, gönderim, durum takibi; banka bilgisi e-belge bayrağına göre | Fullstack | Gönderilen belge tekrar gönderilemez; hata durumu yeniden denenebilir |
| [ ] | 8.5 | Patron karar ekranı: kanal bazlı satış, net kâr, stok değeri, açık cari, banka/kasa bakiyesi | Fullstack | Rakamlar ilgili raporlarla birebir |
| [ ] | 8.6 | Kanal fiyatları ve net kâr simülatörü komisyon/kargo verisiyle güncellenir | Fullstack | Simülasyon ile gerçekleşen hak ediş karşılaştırılabilir |

## Sprint 9 — Test, Performans ve Canlıya Geçiş

**Hedef:** Kalite kapıları otomatik; performans ve operasyon canlıya hazır.
**Bağımlılık:** S1–S8.

| | No | Görev | Katman | Kabul kriteri |
|---|---|---|---|---|
| [ ] | 9.1 | Domain unit testleri: posting kuralları, kod üretimi, kapama, hak ediş hesapları | Backend | Domain kural kapsamı ≥ %90 |
| [ ] | 9.2 | Application functional testleri: her command/query için mutlu yol + validation | Backend | Kritik modüllerde kapsam ≥ %80 |
| [ ] | 9.3 | RBAC test matrisi: rol × uç otomatik testi (matristen üretilir) | Backend | Matris ile kod arasında sapma 0 |
| [ ] | 9.4 | Playwright E2E: mal kabul, sayım, tahsilat, cari kapama, B2C ödeme (PayTR test), B2B sipariş, pazaryeri mutabakat, iade | Fullstack | Kritik akışlar CI'da yeşil |
| [ ] | 9.5 | Performans: liste uçlarında sayfalama ve index, N+1 taraması, yavaş sorgu logu (`PerformanceBehaviour`) | Backend | Liste uçları 10k kayıtta < 500 ms (p95) |
| [ ] | 9.6 | CI/CD: build + test + lint + secret taraması; migration script üretimi; 0 uyarı kapısı | DevOps | PR'da kapılar zorunlu |
| [ ] | 9.7 | Üretim hazırlığı: ortam yapılandırması, HTTPS/HSTS, güvenlik başlıkları, rate limiting (giriş, callback), log/izleme, yedekleme ve geri dönüş planı | Backend | Güvenlik başlıkları denetimi geçer; yedekten geri yükleme provası yapılır |
| [ ] | 9.8 | Canlı veri geçişi: firma kurulumu, devir girişleri (stok, cari, kasa/banka), kullanıcı ve rol atamaları | Fullstack | Kurulum sırası (`erp-po.md` §1) ile prova ortamında uçtan uca geçiş |
| [ ] | 9.9 | Kullanıcı dokümantasyonu ve kabul (UAT) | Doküman | UAT kontrol listesi imzalı |

---

## Lite (ayrı ürün) — bu roadmap'te yapılmaz

Basic tamamlandıktan sonra ayrı ürün olarak planlanır. Satırlar yukarıdaki `[L]` görevleri ve bölünen görevlerin Lite kalanlarıdır; kurallar `erp-po.md` içinde `[Lite]` olarak işaretlidir.

| No | Görev | Kaynak |
|---|---|---|
| 4.1-L | Kategori ön değer mirası (stok: kart tipi, birim, satılabilir, satınalınabilir, KDV; cari: cari tipi) | 4.1 |
| 4.4 | Hareket serileri ekranı (Grup + Tip + Alt tür, varsayılan seri). Basic'te belge no belge türü başına otomatik artar, tekildir, önek gömülmez | 4.4 |
| 4.5-L | Miktar/fiyat hassasiyeti 0–5 ve tarih aralıklı maliyet yöntemi | 4.5 |
| 4.6-L | Sayım kilidi | 4.6 |
| 4.7-L | Bölüm bazlı transfer | 4.7 |
| 4.8-L | Satış ve alış fiyat listeleri, cari karta liste bağlama, liste kopyalama | 4.8 |
| 4.9-L | Stok maliyetine giren hizmet (nakliye, işçilik) | 5.3 |
| 4.10-L | Stok kartında temin yeri / satış yeri | 4.10 |
| 5.1-L | Kasa sorumluları sekmesi | 5.1 |
| 5.2-L | Vadeli ve kredi banka hesapları; banka web sitesi ve müşteri temsilcisi alanları | 5.2 |
| 5.4-L | Alacak / borç dekontu, cari hareket fişi, KDV'li tediye makbuzu | 5.4 |
| 5.6-L | Gelir kartı, gider analizi, satış KDV, gelir tablosu alanı, bütçe sekmesi | 5.6 |
| 5.8-L | Mükellef sorgulama servisi; cari kart Ek Bilgiler (Mersis No, Harcama Birimi VKN, Satış Notu, E-Fatura URN) | 5.8 |
| 6.1–6.4 | Cari bakiye kapama (manuel, FIFO, kısmi, iptal) | 6.1–6.4 |
| 6.5-L | Ekstrede açık/kapalı hareket ayrımı | 6.5 |
| 6.6 | Yaşlandırma raporu | 6.6 |
| L.1 | Ticari işlem grubu, fiyat tipi, müşteri fiyat grubu, özel kodlar | Entegrasyon listesi |
| L.2 | Satış temsilcisi, bölge, şube ve müşteri ilişkileri | Entegrasyon listesi |
| L.3 | Bağlantı / koşul / proje (4.11 cari kart sözleşmeleri ön adımdır), talep | Entegrasyon listesi |
| L.4 | Malzeme özellik setleri, malzeme bileşen, alternatif ürün, müşteriye özel ürün ve fırsat ürünleri, indirim kartı | Entegrasyon listesi |
| L.5 | Ödeme planı / geri ödeme planı, müşteri–ambar ilişkisi, uygun olmayan teslim tarihleri | Entegrasyon listesi |
