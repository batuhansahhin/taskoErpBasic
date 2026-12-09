# Tasko ERP Basic — Frontend Kararları

Bu dosya ön yüzün kullanıcıya görünen kararlarını toplar. Kod kuralları `.claude/rules/frontend.md` içindedir; bu dosyada yer alan bir karar ile çelişen kural bu dosyaya göre güncellenir.

Hedef kullanıcı: mağaza sahibi veya çalışanı. Ekranlar günlük iş sırasına göre düzenlenir ve teknik dil yerine iş dili kullanılır.

## 1. Menü

### 1.1 İlkeler

1. **Sıra günün işine göre:** Satış → Stok → Cari → Kasa ve Banka → Raporlar → Temel Veriler & Ayarlar.
2. **En fazla iki seviye:** grup → ekran. Üçüncü seviye ve iç içe alt gruplar yoktur.
3. **Her ekran tek yerde:** aynı ekran iki grupta görünmez.
4. **İş dili:** "Tahsilat", "Tediye", "Gelen Havale". Teknik ad yalnız ekran başlığının altında küçük yazılır.
5. **Rol filtresi:** yetkisi olmayan grup hiç görünmez; pasif olarak gösterilmez.
6. **Grup durumu hatırlanır:** açık ve kapalı grup tarayıcıda saklanır.
7. **Rozet yalnız iş bekleyen yerde:** örnek "Bekleyen sipariş (3)". Dekoratif sayı yoktur.
8. **Hızlı erişim:** üst barda "+ Yeni" ve Ctrl+K arama.
9. **Ölü link yok:** ekran teslim edilmeden menüye eklenmez (`cleanup-and-scope.mdc`).

### 1.2 Ağaç (sprint sırasıyla açılır)

Referans liste (Logo menüsü) eleyerek oluşturuldu. Basic kapsamı dışındakiler ağaca alınmadı: çek/senet, teminat, POS kredi kartı girişi ve tahsilatı, kur farkı dekontları, alış ve satış faturaları, irsaliyeler, satınalma siparişleri, proforma, ilaç ve teknolojik destek faturaları, e-fatura, e-irsaliye, e-bankacılık, e-SMM, fiyat listeleri, depo transferi, fire, manuel çıkış, işletme içi sarf, üretim, şoför listesi, maliyet hesaplama, Lite'a giden cari bakiye kapama ve dekontlar.

| Grup | Ekran | Sprint |
|---|---|---|
| Satış | Mağaza Satışı | 5 |
| Satış | Vitrin Siparişleri | 7 |
| Satış | Bayi Siparişleri | 8 |
| Satış | Pazaryeri Siparişleri | 9 |
| Satış | İade İşlemleri | 10 |
| Satış | E-Arşiv Faturaları | 10 |
| Stok Yönetimi | Stok Kartları | 2 |
| Stok Yönetimi | Hizmet Kartları | 2 |
| Stok Yönetimi | Kategoriler | 2 |
| Stok Yönetimi | Depolar | 2 |
| Stok Yönetimi | Devir Girişi | 3 |
| Stok Yönetimi | Manuel Giriş | 3 |
| Stok Yönetimi | Sayım | 3 |
| Cari Hesaplar | Müşteri Kartları | 2 |
| Cari Hesaplar | Tedarikçi Kartları | 2 |
| Cari Hesaplar | Cari Ekstre | 6 |
| Kasa ve Banka | Kasa Kartları | 2 |
| Kasa ve Banka | Banka Hesapları | 2 |
| Kasa ve Banka | Masraf Kartları | 4 |
| Kasa ve Banka | Finans Fişleri | 4 |
| Raporlar | Stok Hareket Listesi | 6 |
| Raporlar | Stok Envanteri ve Maliyet | 6 |
| Raporlar | Cari Hareket Listesi | 6 |
| Raporlar | Borç/Alacak Özeti | 6 |
| Temel Veriler & Ayarlar | Firma Tanımları | 1 |
| Temel Veriler & Ayarlar | Personel & Yetkiler | 1 |
| Temel Veriler & Ayarlar | Banka Tanımları (banka kurumları ve SWIFT) | 2 |
| Temel Veriler & Ayarlar | Vitrin Ayarları | 7 |
| Temel Veriler & Ayarlar | Ödeme Ayarları | 7 |

Finans fişi tipleri (tahsilat, tediye, gelen ve gönderilen havale, virman, cari devir, masraf fişi) ayrı menü öğesi olarak değil, Finans Fişleri ekranında tip filtresiyle ve "+ Yeni" menüsünden açılır.

## 2. Ekran düzeni

- **Liste ekranı:** sabit şablon `ErpListView` (başlık, arama, kolon, filtre, Dışa Aktar, satır `...` menüsü).
- **Kayıt formu:** `ErpFormShell`. Varsayılan tam sayfa; kullanıcı tercihiyle sağdan çekmece (drawer).
- **Form sekmeleri:** `Genel Bilgiler` ve `Detay Bilgiler`. Tam sayfada dikey, çekmecede yatay sekme.
- **Form aksiyonları:** sağ altta `Vazgeç` ve tek `Kaydet`. Diğer işlemler `Diğer ▾` menüsünde.
- **Satır tıklaması:** kayıt açmaz; açma yalnız `...` menüsünden yapılır.

## 3. Tema ve görünüm

- Üst bardaki hızlı tema düğmesi yalnız Açık ve Koyu arasında geçiş yapar.
- Sistem (otomatik) seçeneği yalnız Firma Ayarları > Görünüm altında bulunur.

## 4. Açık sorular

- Kasa ve Banka grubu ile Cari Hesaplar grubu ayrı mı kalsın, yoksa tek "Finans" grubu altında mı toplansın? Taslakta ayrı tutuldu.
- Vitrin siparişleri ile Bayi siparişleri ayrı grupta mı, yoksa tek bir "Siparişler" altında kanal filtresiyle mi? Sprint 7'de karar verilecek.
