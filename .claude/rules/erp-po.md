---
paths:
  - "src/Domain/**"
  - "src/Application/**"
  - "docs/**"
  - "_bmad-output/**"
---

# ERP iş kuralları (PO / İş Analisti)

Kaynak: Logo Cloud Lite teknik lansman dokümanının kapsam içi bölümleri. Dokümanda olmayan alan eklenmez. Çelişkide `.cursor/rules/cleanup-and-scope.mdc` önce gelir. Tüm tutarlar TL'dir.

Paket: kurallar **Basic** içindir. Lite ayrı üründür ve bu dosyada yer almaz (`docs/LITE-BACKLOG.md`).

Kapsam dışı (kurala alınmaz): çek/senet, döviz/kur ve kur farkı dekontları, ÖTV, tevkifat, konaklama, seri/lot, alternatif birim, POS ve kredi kartı kasa fişleri, teminat, ithalat/ihracat, fason, konsinye, üretim fişleri (talep edilmedikçe).

## 1. Firma ve kurulum

| Konu | Kural |
|---|---|
| Kurulum sırası | Firma → kullanıcı/yetki → stok kartı → depo ve devir → müşteri/tedarikçi ve bakiyeleri → kasa/banka → ilk alım → ilk satış → e-belge |
| Kurulum sihirbazı | `Kurulum` ekranı (Yönetici) adımları bu sırayla kayıtlardan okur; personel isteğe bağlıdır. Önceki zorunlu adım eksikken sonraki yapılmışsa uyarı verir, engellemez |
| Göç doğrulama | Canlıya geçmeden: depo bakiyesi = stok hareketleri, eksi stok yok, finans fişi = cari defter, taslak yok. Eski sistem bakiyeleri (stok, müşteri, tedarikçi, kasa, banka) Excel ile karşılaştırılır; kabul sıfır farktır. Rapor veri değiştirmez |
| Hassasiyet | Miktar ve birim fiyat ondalık hanesi firma ayarıdır (0–5; ön değer miktar 0, fiyat 2); `Şirket Bilgileri` sayfasında Yönetici değiştirir |
| KDV | KDV dahil/hariç; sipariş ve belge ön değeri |
| Negatif stok | Kapalıysa stoğu eksiye düşüren çıkış reddedilir |
| Maliyet yöntemi | Tek, sabit yöntem |
| Depo | İlk firmada `Merkez Depo` oluşur ve hareketlerde ön değer gelir |

## 2. Kategori ve kart

| Konu | Kural |
|---|---|
| Hiyerarşi | Ana kategori → alt kategori (örn. `150` → `150.01`). Tüm kart türleri kategori taşır |
| Ön değer | Varsayılan kategori `000-Kategorisiz Kartlar` |
| Örnek kategoriler | Kasa `100.01`, banka `102.01`, müşteri `120.01`, tedarikçi `320.01`, gelir/gider `760` / `770` / `780` |
| Stok kart kodu | Kategori kodundan türer, kategori başına dört hane sıra: `KUP-0001`, `150.01-0001` (mevcut `StockCardCodes` kararı) |
| Kodsuz kart | `0000000001` ile başlar; kullanıcı ilk kodu değiştirebilir, sonrakiler bir artar |
| Kaydet | `Kaydet` ilk sekmeyi kaydeder; `Kaydet ve Devam Et` sonraki sekmeye geçer |
| Hareket kilidi | Hareket görmüş kartta kart tipi değiştirilemez ve kart silinemez; bağlı belgeler silinince kilit açılır |
| Stok kartı sekmeleri | Alış fiyatı, satış fiyatı, resim, barkod |
| Hizmet kartı | Satılan veya alınan hizmet (örn. göz muayenesi, cam montajı): stok kartı yapısında `Service` tipi; stok ve maliyet tutulmaz, fiyat ve KDV taşır; stok fişine eklenmez, yalnız mağaza satış fişine satır olarak girer. |
| Fiyat | Fiyat stok kartındadır: alış fiyatı ve satış fiyatı (mağaza ve web sitesi). Web fiyatı 0 ise mağaza fiyatı kullanılır. Manuel girişte birim maliyet girilmezse alış fiyatı gelir. Pazaryeri fiyatı kanal fiyat ekranında; boşsa kartın mağaza fiyatı. Fiyat listesi yoktur. |

## 3. Belge serisi

Basic: kart ve belge no türü başına otomatik bir artar ve tekildir. Biçim `ÖNEK-SAYI` (`NumberSeriesCatalog.Format`; önek boşsa yalnız sayı). Önek (en fazla 6 karakter: harf, rakam, nokta) ve hane (1–10) firma ayarıdır; `Kart Açma ve Fiş Kalıpları` sayfasında Yönetici değiştirir. Önek koda gömülmez, değişiklik yalnız sonraki numaralara uygulanır; mevcut numaralar değişmez. Belge türü başına tek seri vardır; çoklu seri veya seri seçimi yoktur.

## 4. Stok hareketleri

| Konu | Kural |
|---|---|
| Tek belge | Tüm stok fişleri tek `StockDocument`; tip `StockDocumentType` ile ayrılır |
| Giriş tipleri | Manuel giriş, devir giriş (Excel aktarımı kabul eder), sayım farkı giriş, iade giriş, diğer giriş |
| Çıkış tipleri | Manuel çıkış, fire, işletme içi sarf, sayım farkı çıkış, diğer çıkış |
| Basic ekranları | Yalnız Devir Girişi, Manuel Giriş (tedarikçi seçilirse tedarikçi borcu) ve Sayım (depo bazında fark fişi). Diğer tipler arka planda kalır |
| Muhasebe | Manuel giriş/çıkış depoyu günceller, cari satırı yazmaz |
| Çıkış maliyeti | Çıkış fişlerinin birim fiyatı maliyet çalışınca güncellenir |
| Depo transferi | Kaynak depoyu azaltır, hedef depoyu artırır |
| Sayım sonuç fişi | Depo bazında fiili − kayıtlı farka göre giriş veya çıkış üretir. Giriş birim fiyatı o günün envanter maliyeti; çıkış maliyet yönteminden gelir |

## 5. Cari, kasa, banka

| Konu | Kural |
|---|---|
| Müşteri / tedarikçi | Ayrı kartlar; ayrım rapor içindir, ters kayıt engellenmez |
| Cari tipi | Şirket (VKN) veya Kişi (TCKN); ön değer Şirket |
| Adres | Her adres tipinde bir birincil adres; belgeye otomatik gelir |
| Kasa tipi | Nakit veya şirket kredi kartı; zorunlu seçim, yalnız TL, kategori `100.01`. Hareket görmüş kasanın tipi değişmez ve kasa silinmez. Kart ile tahsilat banka kartına yazılır (POS kasası yok). |
| Banka tanımı | Banka kurumu: ad ve isteğe bağlı SWIFT/BIC (8 veya 11 karakter, firma içinde tekil). Başlangıç listesi içe aktarılır; tekrar içe aktarma yalnız boş SWIFT'i doldurur. Hesabı olan banka silinmez. |
| Banka hesabı | IBAN'lı hesap bir bankaya bağlanır; SWIFT bankadan gelir. Kategori (`102`, `102.01`, `102.02`) hesapta popup ile seçilir veya boş bırakılır (ön değer `102.01`). Kod ERP üretir: kategori kodu + sıra (`102.01-0001`); kategori boşsa `102.01` sırası. Tip: Vadesiz, Vadeli (vade bitiş tarihi isteğe bağlı), Kredili Mevduat (limit zorunlu). Hareket görmüş hesabın tipi, IBAN'ı ve bankası değişmez, hesap silinmez (kasa ile aynı kilit). |
| IBAN | Zorunlu ve firma içinde tekil |
| E-belge bayrağı | Banka hesabı `E-Belge = Evet` ise banka bilgisi e-arşiv çıktısına eklenir |
| Mağaza satışı | Satış fişi (`StoreSale`, önek `SF`): stok ve hizmet kartı satırları, fiyat ve KDV karttan (fiyat KDV dahil, satırda değiştirilebilir). Hizmet satırı yalnız satış fişinde kullanılır, stok düşmez. Ödeme Nakit → nakit kasa (Tahsilat Makbuzu), Kart → banka (Gelen Havale), Veresiye → müşteri cari; ödemeler toplamı satış tutarına eşit olmalı. Müşteri seçilmezse sistem kartı `Perakende Müşteri` kullanılır (silinmez, pasife alınmaz, veresiye kabul etmez). Stok, cari, kasa/banka tek transaction'da yazılır; tamamlanan satış değiştirilmez/silinmez. Yazar kasa / POS entegrasyonu yoktur; gün sonu kasa kapanışı yoktur |
| Satış iadesi | İade fişi (`ReturnIn`) işlenmiş mağaza, vitrin veya pazaryeri satışına bağlanır; miktar satılan − önceki iadelerle sınırlıdır. Tutar satışın müşterisine iade alacağı olarak yazılır (kargo ve indirim oransal); para iadesi Finans Fişleri'nden yapılır. Hasarlı iade stoğa girip fireyle düşer. Pazaryeri iadesinde kesintinin aynı orandaki kısmı masraf iadesiyle geri döner; kargodan sonra gelen iptal aynı yolu kullanır |
| Vitrin satışı | Sipariş, satış belgesi (stok çıkışı), kupon ve ödeme oturumu tek transaction'da yazılır. Kart veya havale ödemesi onaylanınca satış `Perakende Müşteri` carisine borç, tahsilat vitrin tahsilat banka hesabına Gelen Havale olarak işlenir; bir sipariş bir kez işlenir. Tahsilat bankası seçilmemişse kart/havale ile sipariş alınmaz. 30 dakikada tamamlanmayan kart ödemesi siparişi iptal eder; stok ve kupon geri döner. Ödemesi alınmamış sipariş paketlenmez ve sevk edilmez. Kart ödemesi (PayTR) yalnız imzalı sağlayıcı bildirimiyle ve tutar tutarsa onaylanır; tarayıcı dönüşü yalnız durumu okur. Teslimat: Kargo (yeni siparişe varsayılan aktif taşıyıcı atanır, sevk öncesi değiştirilir; takip linki `{kod}` kalıbından) veya ayarla açılan Mağazadan Teslim (kargo ücreti ve taşıyıcı yok) |

## 6. Gelir / gider ve finans fişleri

Masraf kartı miktar takibi yapmaz. Alanlar: kod/ad, gider çalışır, alış KDV. Masraf kartı yalnız masraf fişinde ve masraf iadesinde seçilir; hareket görmüş kart silinmez.

| Fiş | Başlık kartı | Detay kartları |
|---|---|---|
| Tahsilat makbuzu | Kasa borç | Alacak |
| Tediye makbuzu | Kasa alacak | Borç |
| Gelen havale | Banka borç | Alacak |
| Gönderilen havale | Banka alacak | Borç |
| Masraf fişi (detayda KDV) | Alacak | Borç |
| Masraf iadesi (ör. pazaryerinin geri verdiği komisyon) | Borç | Alacak |
| Virman | Borç | Alacak |
| Cari devir fişi | Müşteri, tedarikçi, kasa, banka açılış bakiyesi borç/alacak | — |

Finans fişleri tek belge yapısında toplanır (stok fişi kalıbı gibi); fiş tipi başına tablo açılmaz.
