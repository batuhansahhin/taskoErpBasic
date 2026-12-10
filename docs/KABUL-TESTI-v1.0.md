# Kullanıcı kabul testi — Tasko ERP Basic v1.0 (Sprint 10.4)

Test ortamı: canlıya geçecek firma verisinin kopyası veya göç sonrası canlı veri (kesim tarihinden önce). Her senaryo bir kez uçtan uca denenir; sonuç ve not sütunu testi yapan kişi tarafından doldurulur.

| Bilgi | Değer |
|---|---|
| Firma | |
| Sürüm (commit / etiket) | |
| Test tarihi | |
| Testi yapan(lar) | |

## Senaryolar

| No | Sprint | Senaryo | Beklenen sonuç | Sonuç (Geçti/Kaldı) | Not |
|---|---|---|---|---|---|
| K-01 | 1 | Her rol (Yönetici, Depo, Finans, B2C) kendi menüsünü görür; yetkisiz ekran adresi açılmaz | Menü role göre; yetkisiz uç 403 | | |
| K-02 | 1 | İlk girişte zorunlu parola değişimi | Parola değişmeden başka ekran açılmaz | | |
| K-03 | 2 | Firma bilgileri ve ondalık haneler kaydedilir | Belgelerde yeni hane kullanılır | | |
| K-04 | 2 | Stok kartı, kategori, barkod, alış/satış fiyatı ile açılır; Excel aktarımı | Kod kategori serisinden gelir | | |
| K-05 | 2 | Müşteri, tedarikçi, kasa, banka hesabı açılır | IBAN tekil; kod otomatik | | |
| K-06 | 3 | Devir girişi Excel'den aktarılır ve işlenir | Depo bakiyesi artar | | |
| K-07 | 3 | Manuel giriş tedarikçiyle işlenir | Stok artar, tedarikçi borçlanır | | |
| K-08 | 3 | Sayım farkı fişi | Fark kadar giriş/çıkış | | |
| K-09 | 4 | Tahsilat, tediye, gelen/giden havale, virman, masraf fişi | Kasa/banka/cari bakiyeleri doğru | | |
| K-10 | 4 | Cari devir fişi Excel'den | Açılış bakiyeleri carilerde | | |
| K-11 | 5 | Mağaza satışı: nakit, kart, veresiye, karma ödeme; hizmet satırı | Stok düşer; kasa/banka/cari doğru | | |
| K-12 | 6 | Cari ekstre yürüyen bakiye; borç/alacak özeti; stok envanteri | Rakamlar fişlerle tutarlı | | |
| K-13 | 7 | Vitrinde sepet → sipariş → kart (PayTR) ve havale onayı | Satış ve tahsilat bir kez işlenir | | |
| K-14 | 7 | 30 dk tamamlanmayan kart ödemesi | Sipariş iptal, stok ve kupon geri | | |
| K-15 | 8 | Pazaryeri siparişi çekilir, paketlenir, etiket basılır, sevk edilir | Stok düşer; kesinti masraf fişi | | |
| K-16 | 8 | Hakediş ekranı beklenen ödemeyi gösterir | Tutar = satış − kesinti | | |
| K-17 | 9 | Mağaza satışından kısmi iade; hasarlı iade | Müşteriye alacak; hasarlı fire | | |
| K-18 | 9 | Pazaryeri iadesi / kargo sonrası iptal | Kesintinin oranı masraf iadesiyle döner | | |
| K-19 | 9 | E-arşiv: satış ve iade faturası kesilir; iptal edilip yeniden kesilir | Tek fatura; iptal numarası saklanır | | |
| K-20 | 10 | Kurulum ekranı adımları ve sıra uyarısı | Eksik adım listelenir | | |
| K-21 | 10 | Göç doğrulama: iç kontroller ve bakiye karşılaştırması | Tümü geçti, sıfır fark | | |
| K-22 | 10 | Ana liste ekranları gerçek veride akıcı açılır | Ekran açılışı ≤ 1 sn (API ≤ 500 ms) | | |

## Açık konular (kabulden önce karara bağlanır)

- E-arşiv sağlayıcı iptal adresi genel kalıptır; gerçek sağlayıcı sözleşmesiyle doğrulanmalıdır.
- Bireysel müşteri iadelerinin e-arşivde belgelenme şekli mali müşavirle teyit edilmelidir.

## Kabul tutanağı

Yukarıdaki senaryolar denenmiş; "Kaldı" sonuçları ve açık konular aşağıda karara bağlanmıştır.

| Karar | ☐ Kabul ☐ Şartlı kabul ☐ Ret |
|---|---|
| Şartlar / bekleyen düzeltmeler | |

| Rol | Ad Soyad | Tarih | İmza |
|---|---|---|---|
| Firma yetkilisi | | | |
| Product Owner | | | |
| Uygulama danışmanı | | | |
