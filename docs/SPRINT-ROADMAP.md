# Tasko ERP Basic — Sprint Yol Haritası (ERP Basic + B2C, hedef v1.0)

Esas: `CLAUDE.md`, `.claude/rules/backend.md`, `.claude/rules/frontend.md`, `.claude/rules/erp-po.md`.
Kapsam kilidi: yalnız TL. B2B bayi portalı, bayi fiyatı ve bayi sipariş/limit akışları, POS/yazar kasa, çek/senet, döviz/kur, ÖTV, tevkifat, konaklama, seri/lot, birim çevrimi, ithalat/ihracat, fason, konsinye yoktur.
Ürün: mağaza, B2C vitrin ve pazaryeri satışını tek ERP çekirdeğine bağlayan **Basic** ürünüdür. Lite ayrı üründür ve bu yol haritasında yer almaz (`docs/LITE-BACKLOG.md`).

## Tanımlı ilkeler

- **Tek çekirdek:** stok, cari, kasa/banka ve finans fişi tek motordan geçer. Kanallar (mağaza, vitrin, pazaryeri) yalnız satış kaynağıdır, kendi muhasebesi yoktur.
- **Fiyat stok kartındadır:** alış ve satış (mağaza, web) fiyatı. Fiyat listesi yoktur.
- **Ayrı fatura ekranı yoktur:** alış belgesi mal kabulde, satış belgesi kanal satışında ele alınır ve e-arşiv havuzuna bağlanır.
- **Dikey dilim:** her görev Domain + Migration → Application + Endpoint + Functional test → Frontend sırasıyla kapanır.
- **Sprint sonu kapısı:** `dotnet build` (0 hata, 0 uyarı), ilgili `dotnet test`, `npx tsc --noEmit`, `npm run build`, ve sprintin kabul senaryosunun tarayıcıda uçtan uca denenmesi.

İşaretleme: `[ ]` bekliyor, `[x]` tamamlandı.

| Sprint | Ad | Akış kapatır | Dayanak |
|---|---|---|---|
| 0 | Ürün kilidi | Kapsam, kural dosyalarının tek kaynak olması, Lite ayrımı | — |
| 1 | Güvenlik ve yetki | Giriş, roller (Administrator, StockClerk, Finance, B2CManager), 403 testleri | 0 |
| 2 | Firma ve tanımlar | Firma, depo, kategori, stok kartı (fiyat kartta), hizmet kartı, müşteri/tedarikçi, kasa, banka; B2B temizliği | 1 |
| 3 | Stok girişi | Devir giriş, manuel giriş (tedarikçi seçilince borç oluşur), sayım farkı | 2 |
| 4 | Finans fişi | Tek fiş motoru; tahsilat, tediye, gelen/giden havale, virman, cari devir, masraf | 2 |
| 5 | Mağaza satışı | Satış fişi (stok ve hizmet satırları), nakit → kasa, kart → banka, veresiye → cari; stok düşer | 3, 4 |
| 6 | Cari ekstre ve raporlar | Yürüyen bakiyeli ekstre, borç/alacak özeti, stok envanteri | 4, 5 |
| 7 | Vitrin (B2C) ve ödeme | Katalog, sepet, sipariş; PayTR ödeme; havale onayı | 2, 4, 5 |
| 8 | Pazaryeri | Sipariş çekme, stok senkronu, komisyon ve hakediş | 5, 7 |
| 9 | İade ve e-Arşiv | İade fişi (mağaza, vitrin, pazaryeri), e-arşiv fatura havuzu | 5, 7, 8 |
| 10 | Canlıya geçiş (v1.0) | Performans, veri göçü, kurulum sihirbazı, kullanıcı kabulü | 1–9 |

---

## Sprint 0 — Ürün kilidi

**Hedef:** Kapsam ve kurallar tek kaynaktan okunur; Lite ayrılır.

| | No | Görev | Katman | Kabul kriteri |
|---|---|---|---|---|
| [x] | 0.1 | Bu yol haritası yazılır; eski sprint tabloları ve `[L]` satırları kaldırılır | Doküman | Tek sprint listesi var |
| [x] | 0.2 | Lite maddeleri `docs/LITE-BACKLOG.md` dosyasına taşınır | Doküman | Basic yol haritasında `[L]` satırı yok |
| [x] | 0.3 | `erp-po.md` ve Cursor kopyasından `[Lite]` etiketleri ve "Basic karşılığı" satırları kalkar; kopya gövdesi birebir aynı kalır | Doküman | Diff gövdesi boş |
| [x] | 0.4 | `CLAUDE.md` paket satırı Lite'ı yalnız "ayrı ürün" olarak anar | Doküman | 100 satır sınırı içinde |

---

## Sprint 1 — Güvenlik ve yetki

**Durum:** Tamamlandı (önceki sprint 1–3 kapsamı). Kabul: her command/query `[Authorize(Roles=...)]` taşır, her yeni uç için yanlış rol → 403 testi var.

## Sprint 2 — Firma ve tanımlar

**Hedef:** Bir firma ilk gününden kullanılabilir tanımlarla açılır.

| | No | Görev | Katman | Kabul kriteri |
|---|---|---|---|---|
| [x] | 2.1 | Firma profili, numara serileri, KDV varsayılanı | Fullstack | Testli |
| [x] | 2.2 | Stok kartı kategori ağacı ve kod üretimi (`StockCardCodes`) | Fullstack | Kodlar atomik sıralı |
| [x] | 2.3 | Depo tanımı; ilk firmada `Merkez Depo` | Fullstack | Testli |
| [x] | 2.4 | Müşteri ve tedarikçi kartları (adres, iletişim, banka hesabı, risk) | Fullstack | Testli |
| [x] | 2.5 | Kasa kartı: Nakit / Şirket Kredi Kartı, `100.01`, TL | Fullstack | Testli; hareket kilidi 2.8'de gerçek hareketle test edilir |
| [x] | 2.6 | Banka tanımları (ad, SWIFT, içe aktarma) ve banka hesabı (kategori popup, kod ERP üretir, vadesiz/vadeli/kredili mevduat, IBAN zorunlu ve tekil `TR` + mod-97, E-Belge bayrağı) | Fullstack | Aynı IBAN ikinci kez kaydedilemez; hesabı olan banka silinemez |
| [x] | 2.7 | Stok kartında alış, mağaza, web ve bayi fiyatı (web ve bayi 0 ise mağaza fiyatı); fiyat listeleri, `StockCardPrice` ve cari fiyat listesi alanları kaldırılır; mağaza ve web fiyatı karta taşınır | Fullstack | Vitrin, bayi ve Manuel Giriş fiyatları karttan gelir; testli |
| [x] | 2.8 | Hizmet kartı: stok kartında `Service` tipi, stoksuz; stok fişine eklenemez | Fullstack | Hizmet satılınca stok bakiyesi oluşmaz; testli |
| [x] | 2.9 | Lite kalıntılarının temizliği: fiyat listesi (2.7), stok kartı temin yeri / satış yeri (4.10-L), cari kart Ek Bilgiler (5.8-L) | Fullstack | Menüde ölü link yok; testler yeşil |
| [x] | 2.10 | Mevcut B2B kod, rota ve `DealerPrice` temizliği: bayi portalı (`/bayi`), `Sales/B2B`, bayi ataması ve giriş bilgileri, stok kartında bayi fiyatı / B2B yayın / min. sipariş; kolonlar migration ile silinir. `SalesChannel.B2B`, `SalesChannelGroup.B2B`, `StockDocumentType.B2BSale` sayıları geçmiş belgeler için korunur, yeni kayıt üretmez | Fullstack | Menüde ve kodda bayi izi yok; `/bayi` açılmaz; testler yeşil |

## Sprint 3 — Stok girişi

**Hedef:** Ürün stoka girer; tedarikçi seçilirse borç oluşur.

| | No | Görev | Katman | Kabul kriteri |
|---|---|---|---|---|
| [x] | 3.1 | Tek `StockDocument` ve `DocumentPostingRules` (golden slice) | Backend | Yeni tip tablo açmaz |
| [x] | 3.2 | Devir giriş (Excel aktarımı dahil) | Fullstack | Testli |
| [x] | 3.3 | Manuel giriş: birim maliyet kartın alış fiyatından gelir (boşsa son alış maliyeti); tedarikçi seçilince tedarikçi borcu | Fullstack | Borç tutarı satır toplamıyla eşit; testli |
| [x] | 3.4 | Basic ekranları: yalnız Devir Girişi, Manuel Giriş ve Sayım; diğer stok tipleri menüde yok | Frontend | Menüde Manuel Çıkış, Fire, Transfer yok; eski adresler yönlenir |
| [x] | 3.5 | Sayım farkı fişi (depo bazında fiili − kayıtlı) ve Sayım ekranı (`counts/batch`, İşle) | Fullstack | Giriş birim fiyatı envanter maliyeti; ortalama 0 ise alış fiyatı; testli |

## Sprint 4 — Finans fişi

**Hedef:** Her para hareketi kasa veya banka ile cariye dengeli yazılır.

| | No | Görev | Katman | Kabul kriteri |
|---|---|---|---|---|
| [x] | 4.1 | Tek `FinanceDocument` + `FinanceDocumentLine` + `FinancePostingRules` (stok fişi kalıbı); taslak → `Post` | Backend | Tablo fiş tipi başına açılmaz; dengesiz fiş reddedilir |
| [x] | 4.2 | Fiş tipleri: Tahsilat, Tediye, Gelen Havale, Gönderilen Havale, Virman, Cari Devir, Masraf Fişi (detayda KDV) | Backend | Her tip için yön testli |
| [x] | 4.3 | Masraf kartı (`770`): kod/ad, gider çalışır, alış KDV | Fullstack | Yalnız masraf fişinde seçilir |
| [x] | 4.4 | Mevcut tahsilat, ödeme ve açılış komutları fiş motoruna taşınır | Backend | Doğrudan cari yazan kod kalmaz; bakiyeler değişmez |
| [x] | 4.5 | Kasa ve banka hareket kilidi (gerçek hareketle): tip, IBAN ve silme engeli | Backend | Hareket görmüş kart değiştirilemez / silinemez |
| [x] | 4.6 | Finans fişleri ekranı (liste, tip filtresi, İşle, cari kısayolları); kasa ve banka bakiye listesi | Frontend | İşlenmiş fiş değiştirilemez; bakiye = hareket toplamı |

## Sprint 5 — Mağaza satışı

**Hedef:** Gözlükçü akışı baştan sona çalışır: alış, ödeme, kart borcu kapatma, mağazada satış.

| Senaryo adımı | Görev |
|---|---|
| Yapı Kredi şirket kartını kasa kartı olarak açar | 2.5 |
| Tedarikçiden mal alır, Manuel Giriş ile girer | 3.3 |
| Mal bedelini şirket kartıyla öder (Tediye) | 4.2 |
| Kart borcunu bankadan kapatır (Virman: banka alacak, şirket kartı kasası borç) | 4.2 |
| Mağazada ürün ve hizmet satar | 5.1–5.3 |

| | No | Görev | Katman | Kabul kriteri |
|---|---|---|---|---|
| [x] | 5.1 | Satış fişi: stok ve hizmet satırları, fiyat karttan; ödeme Nakit → kasa, Kart → banka, Veresiye → müşteri cari; stok düşer | Fullstack | Stok, kasa/banka ve cari tek transaction'da yazılır |
| [x] | 5.2 | Satış ekranı: barkod ile satır ekleme, ödeme seçimi, fiş özeti | Frontend | Sabit sayfa şablonu; tek satırda tekrar barkod artırır |
| [x] | 5.3 | Gözlükçü uçtan uca kabul senaryosu (otomatik test) | Backend | Stok, kasa, banka ve cari bakiyeleri beklenen değerde |

## Sprint 6 — Cari ekstre ve raporlar

| | No | Görev | Katman | Kabul kriteri |
|---|---|---|---|---|
| [x] | 6.1 | Cari ekstre: tüm hareketler, yürüyen bakiye | Fullstack | Müşteri ve tedarikçi için çalışır |
| [x] | 6.2 | Borç/alacak özet raporu (ay bazında); satış raporunda kanal grupları Mağaza, Vitrin, Pazaryeri | Fullstack | Excel dışa aktarım |
| [x] | 6.3 | Stok envanter ve maliyet raporu | Fullstack | Bakiye = hareket toplamı |
| [x] | 6.4 | Cari kart kısayolları: Ekstre, Tahsilat, Tediye, Havale, Virman | Frontend | İlgili cari seçili açılır |

## Sprint 7 — Vitrin (B2C) ve ödeme

| | No | Görev | Katman | Kabul kriteri |
|---|---|---|---|---|
| [x] | 7.1 | Ortak satış servisi (mağaza ve vitrin; pazaryeri 8.1'de bağlanır): kanal siparişi → stok çıkışı + müşteri cari + tahsilat | Backend | Tek kayıt yolu; testli |
| [x] | 7.2 | Vitrin siparişi tek transaction'da (sipariş + ERP hareketi) | Backend | Yarım kayıt oluşmaz |
| [x] | 7.3 | PayTR iframe token isteği ve test modu ayarı | Fullstack | Tutar kuruş olarak gönderilir |
| [x] | 7.4 | PayTR callback: HMAC-SHA256 doğrulama, idempotent işleme, yanıt `OK` | Backend | Aynı `merchant_oid` tek kez işlenir |
| [x] | 7.5 | Ödeme durumu: bekleyen, başarılı, başarısız; başarısızda stok rezervi serbest | Fullstack | Zaman aşımı testli |
| [x] | 7.6 | Havale/EFT ile sipariş: onay → banka tahsilatı | Fullstack | Onaysız sipariş sevke düşmez |
| [x] | 7.7 | Teslimat şekli ve taşıyıcı tanımı; müşteriye varsayılan | Fullstack | Sipariş ekranında seçilir |
| [x] | 7.8 | Katalog beslemesi: resim, barkod, kategori ağacı, stok ve satış fiyatı | Fullstack | Vitrin katalogu karttan okunur |
| [x] | 7.9 | Menü rolü API yetkisine uyar; tek kaynak `docs/RBAC-MATRIX.md`. Fiyatlar ve Kâr, Ürünü Pazaryerine Bağla → Yönetici + B2C; E-Faturalar → Yönetici + Finans | Frontend | Rolün menüde gördüğü ekran 403 almaz; menü ile rol kümelerini karşılaştıran test var |
| [x] | 7.10 | Panelde herkese açık kayıt kapanır (`/api/Users/register`, `/panel/register`); personeli yalnız Yönetici Personel & Yetkiler ekranından ekler | Fullstack | Girişsiz kayıt 404/403; Yönetici personel ekler |
| [x] | 7.11 | Varsayılan yönetici parolası ilk girişte değiştirilmek zorunda (migration: parola değişmeli bayrağı); demo müşteri/tedarikçi yalnız geliştirmede oluşur | Fullstack | Parola değişene kadar panel açılmaz; canlıda demo cari yok |
| [x] | 7.12 | Giriş hata mesajı Türkçe: "E-posta veya parola hatalı." | Frontend | Giriş ekranında İngilizce metin kalmaz |
| [x] | 7.13 | `docs/TASKO-GIRIS-YETKI-PERSONEL-KOD-REHBERI.md` koda uyar: Basic (Lite değil), düzeltilmiş menü rolleri, kapalı kayıt, ilk giriş parola değişimi | Doküman | Rehber ile kod arasında fark yok |
| [x] | 7.14 | Canlı kurulum: Yönetici hesabı yoksa açılışta `Bootstrap:AdminEmail` / `Bootstrap:AdminPassword` ayarından bir kez oluşur (ilk girişte parola değişir); roller ve boş çekirdek (firma, Merkez Depo, `000` kategorisi) demo veri olmadan kurulur | Backend | Boş canlı veritabanında Yönetici girip parolasını değiştirir; ayar yoksa hesap açılmaz, uyarı loglanır; demo cari/stok oluşmaz |

## Sprint 8 — Pazaryeri

| | No | Görev | Katman | Kabul kriteri |
|---|---|---|---|---|
| [x] | 8.1 | Pazaryeri sipariş çekme (ortak satış servisi üzerinden): kargolanan sipariş o pazaryerinin carisine (`PZR-TRENDYOL`, `PZR-HEPSIBURADA`, `PZR-CICEKSEPETI`) borç yazılır, tahsilat yazılmaz; kargodan sonra iptal aynı tutarı geri alır | Backend | Trendyol ve Hepsiburada mock ile testli |
| [x] | 8.2 | Stok senkronu (`MarketplaceStockSync`): kuyruk tek yerden, `StockPostingService` içinde güncellenir; mağaza satışı, manuel giriş, devir, sayım ve pazaryeri satış/iade dahil. Eşlenmemiş kart kuyruğa girmez | Backend | Stok değişince kuyruk güncellenir |
| [x] | 8.3 | Komisyon ve hakediş: kanal kârı, kargo, kesinti. Kesinti (komisyon + KDV, kargo, ek lojistik, hizmet bedeli + KDV, stopaj; ambalaj ve reklam hariç) siparişte satıra saklanır, kargoda masraf fişiyle `PZR-KESINTI` masraf kartına yazılıp pazaryeri carisinden düşülür; ekran: Pazaryeri Hakedişleri. Kargodan sonra iptal/iadede kesinti iadesi 9.1'de | Fullstack | Hakediş tutarı kanal ayarıyla eşit |
| [x] | 8.4 | Pazaryeri ekranları: sipariş havuzu, paketleme etiketi, eşleme. Toplu işlemler şablonun seçim kutularıyla (`selectionActions`, `onSelectionChange`); sayfaya özel seçim sütunu ve "Tümünü Seç" düğmesi kalktı; Test Siparişi yalnız geliştirmede; hakediş ekranı 8.3'te | Frontend | Sabit şablon |

## Sprint 9 — İade ve e-Arşiv

| | No | Görev | Katman | Kabul kriteri |
|---|---|---|---|---|
| [x] | 9.1 | İade fişi (mağaza, vitrin, pazaryeri): stok girişi ve müşteri carisine alacak. Tek `ReturnIn` fişi `SourceDocumentId` ile satışa bağlı; miktar satılan − önceki iadeler ile sınırlı; tutar cariye yazılan satıştan (kargo, indirim oransal); hasarlı iade fireye çıkar; pazaryeri kesintisi oransal Masraf İadesi (`ExpenseRefund`) ile geri döner; kargodan sonra iptal aynı yolu kullanır; serbest iade (`RecordReturn`, stok fişinden `ReturnIn`) kaldırıldı. Ekran: İade İşlemleri, vitrin siparişinde İadeyi Al | Fullstack | Satış belgesine bağlı |
| [x] | 9.2 | e-Arşiv fatura havuzu: satış ve iadelerden fatura üretimi. Havuz: mağaza satışı, kargolanmış pazaryeri/vitrin satışı, faturalı satışın iadesi (satış faturasına atıfla). Tek fatura: faturalı belge yeniden kesilmez, numara firmada tekil (indeks), her kesilen fatura hemen kaydedilir. İptal: sağlayıcıda iptal, numara `CancelledInvoiceNo`'da saklanır, belge havuza döner; faturalı iadesi olan satış önce iade iptal edilmeden iptal edilmez. Sağlayıcı iptal adresi genel kalıp, gerçek sözleşme doğrulanmadı | Fullstack | Tek fatura, iptal yolu testli |

## Sprint 10 — Canlıya geçiş (v1.0)

| | No | Görev | Katman | Kabul kriteri |
|---|---|---|---|---|
| [x] | 10.1 | Performans ölçümü ve sorgu iyileştirmesi. Açıkça çalışan ölçüm testi (`TestCategory=Performance`) 2.000 kart, 1.000 müşteri, 5.500 belgeyle 19 liste ucunu ölçer; hedef 500 ms. En yavaş uç 97 ms, iyileştirme gerekmedi (`docs/PERFORMANS-v1.0.md`). Ölçüm SQLite üzerindedir | Backend | Liste uçları hedef süre içinde |
| [x] | 10.2 | Kurulum sihirbazı: firma → kullanıcı → kart → bakiye sırası. `Kurulum` ekranı (Yönetici) 9 adımı kayıtlardan okur (personel isteğe bağlı), her adımdan ilgili ekrana gider; önceki zorunlu adım eksikken yapılan adım "Sıra dışı" uyarısı alır. Ana Sayfa'da tamamlanmamış kurulum kartı | Fullstack | Sıra dışı adımda uyarı |
| [x] | 10.3 | Veri göçü kontrol listesi ve doğrulama raporu. `Göç Doğrulama` ekranı (Yönetici, Finans): stok bakiyesi = hareketler, eksi stok, finans fişi = cari defter, taslak yok; eski sistem bakiyeleri Excel şablonuyla karşılaştırılır (sıfır fark testli). Demo açılış stoğu artık işlenmiş devir fişiyle tohumlanır. Kontrol listesi `docs/VERI-GOCU.md` | Backend | Bakiye karşılaştırması sıfır fark |
| [ ] | 10.4 | Kullanıcı kabul testi ve yayın. Senaryolar ve tutanak `docs/KABUL-TESTI-v1.0.md`, yayın adımları `docs/YAYIN-v1.0.md` hazır; **imza bekliyor** | Doküman | Kabul tutanağı imzalı |
