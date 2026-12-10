# Veri göçü kontrol listesi — v1.0 (Sprint 10.3)

Eski sistemden Tasko'ya geçişte adımlar kurulum sırasıyla yapılır (`Temel Veriler & Ayarlar → Kurulum`). Her adım bitince `Göç Doğrulama` ekranıyla kontrol edilir. Kabul ölçütü: **iç kontroller geçti ve bakiye karşılaştırması sıfır fark**.

## 1. Hazırlık (eski sistemde)

| | Adım | Çıktı |
|---|---|---|
| [ ] | Geçiş tarihini belirle; o gün eski sistemde yeni hareket girme | Kesim tarihi |
| [ ] | Eski sistemden stok miktarı listesi al (kart kodu, depo, miktar, birim maliyet) | Stok listesi |
| [ ] | Müşteri ve tedarikçi bakiye listesi al (kod, borç/alacak) | Cari bakiyeler |
| [ ] | Kasa ve banka bakiyelerini al | Kasa/banka bakiyeleri |
| [ ] | Bu dört listeden `Bakiye Kontrol` şablonunu doldur (`Göç Doğrulama → Şablon İndir`) | Kontrol dosyası |

## 2. Aktarım (Tasko'da, kurulum sırasıyla)

| | Adım | Ekran |
|---|---|---|
| [ ] | Firma bilgileri: unvan, vergi dairesi, vergi no, adres; ondalık haneler | Şirket Bilgileri |
| [ ] | Personel ve rolleri | Personel & Yetkiler |
| [ ] | Stok kartları (kod eski sistemle aynı tutulursa karşılaştırma doğrudan eşleşir) | Stok Kartları (Excel aktarımı) |
| [ ] | Depolar ve açılış stoğu; devir fişlerini **işle** | Depolar, Devir Girişi (Excel) |
| [ ] | Müşteri ve tedarikçi kartları | Müşteri / Tedarikçi Kartları (Excel) |
| [ ] | Kasa ve banka hesapları | Kasa Kartları, Banka Hesapları |
| [ ] | Cari, kasa ve banka açılış bakiyeleri: Cari Devir Fişi; fişleri **işle** | Finans Fişleri (Excel aktarımı) |
| [ ] | Demo verileri (Demo Malzeme, Demo Müşteri, hediye dükkânı kartları) canlı veride kullanılmayacaksa pasife al veya sil | İlgili kart ekranları |

## 3. Doğrulama

| | Kontrol | Beklenen |
|---|---|---|
| [ ] | Stok bakiyesi = stok hareketleri | Geçti |
| [ ] | Eksi stok yok | Geçti |
| [ ] | Finans fişi = cari defter | Geçti |
| [ ] | Bekleyen taslak yok | Geçti |
| [ ] | `Bakiyeleri Karşılaştır` ile kontrol dosyası | "Sıfır fark", hatalı satır yok |
| [ ] | Karşılaştırma ve kontrol listesini Excel'e aktar, kabul tutanağına ekle | Ek dosya |

Fark çıkarsa: eksik/yanlış devir fişini düzeltici fişle (devir veya cari devir) gider, yeniden karşılaştır. İşlenmiş fiş silinmez.

## İşaret kuralları

- Stok: miktar (birim kartın birimi).
- Müşteri: borç bakiyesi **+**, alacak bakiyesi **−**.
- Tedarikçi: bizim borcumuz **+**, alacağımız **−**.
- Kasa ve banka: bakiye (giriş − çıkış).
- Depo Kodu boşsa stok tüm depoların toplamıyla karşılaştırılır.
