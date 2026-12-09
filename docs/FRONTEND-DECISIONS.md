# Tasko ERP Basic — Frontend Kararları

Bu dosya ön yüzün kullanıcıya görünen kararlarını toplar. Kod kuralları `.claude/rules/frontend.md` içindedir; bu dosyada yer alan bir karar ile çelişen kural bu dosyaya göre güncellenir.

Hedef kullanıcı: mağaza sahibi veya çalışanı. Ekranlar günlük iş sırasına göre düzenlenir ve teknik dil yerine iş dili kullanılır.

## 1. Menü

### 1.1 İlkeler

1. **Sıra günün işine göre:** Satış → Stok → Cari → Kasa ve Banka → Raporlar → Ayarlar.
2. **En fazla iki seviye:** grup → ekran. Üçüncü seviye ve iç içe alt gruplar yoktur.
3. **Her ekran tek yerde:** aynı ekran iki grupta görünmez.
4. **İş dili:** "Tahsilat", "Tediye", "Gelen Havale". Teknik ad yalnız ekran başlığının altında küçük yazılır.
5. **Rol filtresi:** yetkisi olmayan grup hiç görünmez; pasif olarak gösterilmez.
6. **Grup durumu hatırlanır:** açık ve kapalı grup tarayıcıda saklanır.
7. **Rozet yalnız iş bekleyen yerde:** örnek "Bekleyen sipariş (3)". Dekoratif sayı yoktur.
8. **Hızlı erişim:** üst barda "+ Yeni" ve Ctrl+K arama.
9. **Ölü link yok:** ekran teslim edilmeden menüye eklenmez (`cleanup-and-scope.mdc`).

### 1.2 Ağaç (sprint sırasıyla açılır)

| Grup | Ekranlar | Sprint |
|---|---|---|
| Satış | Mağaza Satışı, Vitrin Siparişleri, Bayi Siparişleri, Pazaryeri Siparişleri | 5, 7, 8, 9 |
| Stok | Stok Kartları, Hizmet Kartları, Kategoriler, Depolar, Devir Girişi, Manuel Giriş, Sayım | 2, 3 |
| Cari | Müşteriler, Tedarikçiler, Cari Ekstre | 2, 6 |
| Kasa ve Banka | Kasa Kartları, Banka Kartları, Finans Fişleri, Masraf Kartları | 2, 4 |
| Raporlar | Stok Envanteri, Borç/Alacak Özeti | 6 |
| Ayarlar | Firma Bilgileri, Kullanıcılar ve Yetkiler, Vitrin Ayarları, Ödeme Ayarları | 1, 2, 7 |

Bu tablo ağacın son hâlidir; bir sprint ekranı teslim etmeden ilgili öğe menüye eklenmez.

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

- Kasa ve banka kartları Finans Kartları altında mı, yoksa ayrı bir Kasa ve Banka grubunda mı? Taslakta ikisi de geçiyor; karar verilmedi.
- Vitrin siparişleri ile Bayi siparişleri ayrı grupta mı, yoksa tek bir "Siparişler" altında kanal filtresiyle mi? Sprint 7'de karar verilecek.
