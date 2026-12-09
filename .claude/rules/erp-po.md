---
paths:
  - "src/Domain/**"
  - "src/Application/**"
  - "docs/**"
  - "_bmad-output/**"
---

# ERP iş kuralları (PO / İş Analisti)

Kaynak: Logo Cloud Lite teknik lansman dokümanının kapsam içi bölümleri. Dokümanda olmayan alan eklenmez. Çelişkide `.cursor/rules/cleanup-and-scope.mdc` önce gelir. Tüm tutarlar TL'dir.

Paket: kurallar **Basic** içindir. `[Lite]` satırları ayrı Lite ürününe aittir; Basic'te uygulanmaz, yerine satırdaki Basic karşılığı geçerlidir (`docs/SPRINT-ROADMAP.md` Lite bölümü).

Kapsam dışı (kurala alınmaz): çek/senet, döviz/kur ve kur farkı dekontları, ÖTV, tevkifat, konaklama, seri/lot, alternatif birim, POS ve kredi kartı kasa fişleri, teminat, ithalat/ihracat, fason, konsinye, üretim fişleri (talep edilmedikçe).

## 1. Firma ve kurulum

| Konu | Kural |
|---|---|
| Kurulum sırası | Firma → kullanıcı/yetki → stok kartı → depo ve devir → müşteri/tedarikçi ve bakiyeleri → kasa/banka → ilk alım → ilk satış → e-belge |
| Hassasiyet | `[Lite]` Miktar ve birim fiyat ondalık hassasiyeti 0–5. Basic: sistem ön değeri, firma ayarı yok |
| KDV | KDV dahil/hariç; sipariş ve belge ön değeri |
| Negatif stok | Kapalıysa stoğu eksiye düşüren çıkış reddedilir |
| Maliyet yöntemi | `[Lite]` Tarih aralığına göre seçilir; aynı aralıkta ikinci yöntem yok; silme yalnızca geçmişten bugüne. Basic: tek, sabit yöntem |
| Depo | İlk firmada `Merkez Depo` + `Merkez Bölüm` oluşur ve hareketlerde ön değer gelir. Bölüm yönetimi `[Lite]` |

## 2. Kategori ve kart

| Konu | Kural |
|---|---|
| Hiyerarşi | Ana kategori → alt kategori (örn. `150` → `150.01`). Tüm kart türleri kategori taşır |
| Ön değer | Varsayılan kategori `000-Kategorisiz Kartlar` |
| Ön değer mirası | `[Lite]` Stok: kart tipi, temel birim, satılabilir, satınalınabilir, alış/satış KDV. Müşteri/tedarikçi: cari tipi |
| Örnek kategoriler | Kasa `100.01`, banka `102.01`, müşteri `120.01`, tedarikçi `320.01`, gelir/gider `760` / `770` / `780` |
| Stok kart kodu | Kategori kodundan türer, kategori başına dört hane sıra: `KUP-0001`, `150.01-0001` (mevcut `StockCardCodes` kararı) |
| Kodsuz kart | `0000000001` ile başlar; kullanıcı ilk kodu değiştirebilir, sonrakiler bir artar |
| Kaydet | `Kaydet` ilk sekmeyi kaydeder; `Kaydet ve Devam Et` sonraki sekmeye geçer |
| Hareket kilidi | Hareket görmüş kartta kart tipi değiştirilemez ve kart silinemez; bağlı belgeler silinince kilit açılır |
| Stok kartı sekmeleri | Alış fiyatı, satış fiyatı, resim, barkod. Temin yeri (tedarikçi + onun kodu) ve satış yeri (müşteri + onun kodu) `[Lite]` |
| Hizmet kartı | Satılan veya alınan hizmet (örn. göz muayenesi, cam montajı): stok kartı yapısında `Service` tipi; stok ve maliyet tutulmaz, fiyat ve KDV taşır, stok fişine eklenmez. Stok maliyetine giren hizmet (nakliye, işçilik) `[Lite]` |
| Fiyat | Fiyat stok kartındadır: alış fiyatı, satış fiyatı (mağaza ve web sitesi), bayi fiyatı. Pazaryeri fiyatı kanal fiyat ekranında; boşsa kartın satış fiyatı. Fiyat listeleri `[Lite]` |

## 3. Belge serisi

Basic: belge no belge türü başına otomatik bir artar, tekildir, önek gömülmez; seri ekranı yok.

`[Lite]` `Belge Grup + Belge Tip + Alt Belge Türü` bazında seri. Varsayılan seri işareti ve son numara tutulur. Belge no seriye göre bir artar, kullanıcı değiştirebilir, seri içinde tekildir. Önek numaraya gömülmez.

## 4. Stok hareketleri

| Konu | Kural |
|---|---|
| Tek belge | Tüm stok fişleri tek `StockDocument`; tip `StockDocumentType` ile ayrılır |
| Giriş tipleri | Manuel giriş, devir giriş (Excel aktarımı kabul eder), sayım farkı giriş, iade giriş, diğer giriş |
| Çıkış tipleri | Manuel çıkış, fire, işletme içi sarf, sayım farkı çıkış, diğer çıkış |
| Basic ekranları | Yalnız devir giriş ve manuel giriş (tedarikçi seçilirse tedarikçi borcu). Diğer tipler arka planda kalır, menüde ekranı yoktur |
| Muhasebe | Manuel giriş/çıkış depoyu günceller, cari satırı yazmaz |
| Çıkış maliyeti | Çıkış fişlerinin birim fiyatı maliyet çalışınca güncellenir |
| Depo transferi | Kaynak depoyu azaltır, hedef depoyu artırır. Bölüm bazlı transfer `[Lite]` |
| Sayım sonuç fişi | Depo bazında fiili − kayıtlı farka göre giriş veya çıkış üretir. Giriş birim fiyatı o günün envanter maliyeti; çıkış maliyet yönteminden gelir |
| Sayım kilidi | `[Lite]` Sayım tarihi ve öncesine, sayılan depoya yeni hareket yazılmaz |

## 5. Cari, kasa, banka

| Konu | Kural |
|---|---|
| Müşteri / tedarikçi | Ayrı kartlar; ayrım rapor içindir, ters kayıt engellenmez |
| Cari tipi | Şirket (VKN) veya Kişi (TCKN); ön değer Şirket |
| Adres | Her adres tipinde bir birincil adres; belgeye otomatik gelir |
| Kasa tipi | Nakit veya şirket kredi kartı; zorunlu seçim, yalnız TL, kategori `100.01`. Hareket görmüş kasanın tipi değişmez ve kasa silinmez. Kart ile tahsilat banka kartına yazılır (POS kasası yok). Kasa sorumluları `[Lite]` |
| Banka hesap tipi | Vadesiz, kategori `102.01`, hareket kilidi kasa ile aynı. Vadeli ve kredi, web sitesi ve banka temsilcisi `[Lite]` |
| IBAN | Zorunlu ve firma içinde tekil |
| E-belge bayrağı | Banka kartı `E-Belge = Evet` ise banka bilgisi e-arşiv çıktısına eklenir |
| Mağaza satışı | Satış fişi: stok ve hizmet kartı satırları, fiyat karttan. Ödeme Nakit → nakit kasa, Kart → banka, Veresiye → müşteri cari. Yazar kasa / POS entegrasyonu yoktur; gün sonu kasa kapanışı yoktur |
| Cari ek bilgiler | `[Lite]` Mükellef sorgulama servisi; Mersis No, Harcama Birimi VKN, Satış Notu, E-Fatura URN |

## 6. Gelir / gider ve finans fişleri

Gelir/gider kartı miktar takibi yapmaz. Basic alanları: kod/ad, gider çalışır, alış KDV (masraf kartı). `[Lite]` gelir çalışır, gider analizinde kullanılır, satış KDV, gelir tablosu alanı (örn. `632`, `652`), bütçe bilgileri. Masraf kartı yalnız masraf fişinde seçilir; hareket görmüş kart silinmez.

| Fiş | Başlık kartı | Detay kartları |
|---|---|---|
| Tahsilat makbuzu | Kasa borç | Alacak |
| Tediye makbuzu | Kasa alacak | Borç |
| Gelen havale | Banka borç | Alacak |
| Gönderilen havale | Banka alacak | Borç |
| Alacak dekontu `[Lite]` | Borç | Alacak |
| Borç dekontu `[Lite]` | Alacak | Borç |
| Masraf fişi (detayda KDV) | Alacak | Borç |
| Virman | Borç | Alacak |
| Cari hareket fişi `[Lite]` | Satırda seçilir | Satırda seçilir |
| KDV'li tediye makbuzu `[Lite]` | Kasa alacak | KDV matrahı kadar borç |
| Cari devir fişi | Müşteri, tedarikçi, kasa, banka açılış bakiyesi borç/alacak | — |

Finans fişleri tek belge yapısında toplanır (stok fişi kalıbı gibi); fiş tipi başına tablo açılmaz.

## 7. Cari bakiye kapama `[Lite]`

Basic: cari ekstre tüm hareketleri ve yürüyen bakiyeyi gösterir; eşleştirme, açık/kapalı ayrımı ve yaşlandırma yoktur.

| Konu | Kural |
|---|---|
| Amaç | Müşteri veya tedarikçinin borç ve alacak hareketlerini eşleştirmek |
| Manuel | Kullanıcı belirli borç ile belirli alacağı seçip eşleştirir |
| Otomatik (FIFO) | İlk tarihli borç, ilk tarihli alacakla kapanır; kısmi kapama desteklenir, kalan açık bakiye sonraki alacakla kapanır |
| Kabul örneği | 10.000 borç + 8.000 borç; 10.000 alacak ilk borcu kapatır; 5.000 alacak ikinci borcun 5.000'ini kapatır; 3.000 açık kalır |
| İptal | Manuel ve otomatik kapamalar kullanıcı tarafından iptal edilebilir |
| Rapor | Açık/kapalı hareketler ve yaşlandırma belge ve vade tarihine göre |
