# Tasko — Lite Ürün Backlog'u

Lite ayrı bir üründür ve Basic yol haritasında (`docs/SPRINT-ROADMAP.md`) yer almaz. Buradaki maddeler Basic bittikten sonra ayrı bir plana alınır. Kurallarda Lite maddeleri `erp-po.md` içinde değil bu dosyada tutulur.

## Yol haritasından taşınan `[L]` maddeleri

| Kaynak | Görev | Katman | Kabul kriteri |
|---|---|---|---|
| 4.4 | Hareket serileri ekranı: Grup + Tip + Alt tür, varsayılan seri, son numara; belge no seri içinde tekil, önek gömülmez | Fullstack | Tüm stok fişleri numarayı seriden alır; tekillik DB index'i ile korunur |
| 6.1 | Cari bakiye kapama domain modeli (eşleşme kaydı: borç hareketi, alacak hareketi, tutar, tarih, tür) | Backend | Bir hareket birden çok kısmi eşleşmeye girebilir; toplam hareket tutarını aşamaz |
| 6.2 | Manuel kapama: belirli borç ↔ belirli alacak | Fullstack | Müşteri ve tedarikçi için ayrı ayrı çalışır |
| 6.3 | Otomatik FIFO kapama + kısmi kapama | Backend | Lansman örneği (10.000 + 8.000 borç; 10.000 + 5.000 alacak → 3.000 açık) testte birebir |
| 6.4 | Kapama iptali (manuel ve otomatik) | Fullstack | İptal sonrası hareketler yeniden açık görünür |
| 6.6 | Yaşlandırma raporu (belge tarihi ve vade tarihi bazlı) | Fullstack | Kapama verisinden üretilir; testli |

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
| 5.2-L | Taksitli kredi ve yatırım fonu hesapları; banka web sitesi ve müşteri temsilcisi alanları (vadeli ve kredili mevduat Basic'e alındı, Sprint 2.6) | 5.2 |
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
| L.6 | Personel yıllık izin takvimi (14 gün hak, Planlandı/Onaylandı, kendi iznini onaylayamama), özel rol ve sayfa bazlı Görür/Düzenler yetki matrisi | Personel Yönetimi spesifikasyonu (2026-12-11) |
