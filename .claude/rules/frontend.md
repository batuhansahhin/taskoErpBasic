---
paths:
  - "src/Web/ClientApp/**"
---

# Frontend kuralları (React 19 + Vite + TS + CoreUI)

## Kod

| Konu | Kural |
|---|---|
| Dil | Strict TypeScript. Yeni `.jsx`/`.js` yok; `any` yok |
| API | Tüm çağrılar `src/features/<modül>/api/*Api.ts` içinde `shared/api/httpClient.ts` ile; sayfada `fetch` yok |
| Üretilen | `web-api-client.ts` ve `wwwroot/openapi/v1.json` elle düzenlenmez, import edilmez |
| Rota / menü | Rota `app/router.tsx`, menü `app/navigation.ts`; panel yolu `panelPath()` → `/panel/...` |
| Menü ağacı | Ana Sayfa · Temel Veriler (Kart Açma, Fiş Kalıpları, Banka Tanımları, `Sistem & Entegrasyon` yalnız Yönetici) · Stok Yönetimi · Finans Yönetimi (Cari Kartlar, Finans Kartları, Finans Fişleri) · Satış & Sipariş · E-Dönüşüm · E-Ticaret & Pazaryeri (B2C Vitrin, Pazaryeri) · Raporlar · Ayarlar (Şirket Bilgileri & Kurulum, Personel Yönetimi, Sistem Kayıtları, Görünüm ve Erişilebilirlik). Tek öğeli alt grup açılmaz. Birden çok mevcut ekran tek öğede `ErpTabbedPage` (`?sekme=`) ile birleşir; kaldırılan rota silinmez, yeni hedefe `Navigate` ile yönlenir. Ctrl+K aynı ağacı rol filtresiyle arar. Yeni tanım ekranı yalnız teslim edildiğinde eklenir |
| Personel Yönetimi | `Ayarlar → Personel Yönetimi` (Yönetici): **Personeller** (liste, `...` → Özet / Düzenle / Şifre Belirle / Sil; ekleme sonrası tek kullanımlık `XXXX-XXXX` giriş kodu bir kez gösterilir) ve salt-okunur **Rol ve Yetkiler** (4 sabit rol; ekran erişimi `navigation.ts` rollerinden üretilir). Sil hesabı kalıcı kilitler, kayıt silinmez. Özel rol ve izin takvimi yok (`docs/LITE-BACKLOG.md` L.6) |
| Yüzey izolasyonu | Vitrin `/`, müşteri hesabı `/hesabim/...`, panel `/panel` kimlikleri ayrıdır |

## Sabit sayfa şablonu (istisnasız)

Referans: **Stok Kartları Listesi** (`features/inventory/StockCardsPage.tsx`). Tüm ERP liste, kart ve fiş sayfaları `shared/components/coreui/ErpListView` ile bu şablona uyar.

| Bölge | Kural |
|---|---|
| Üst başlık barı | Solda başlık + tek satır açıklama (sayfa başlıklarında ikon kullanılmaz). Sağda tek hizada: `Filtrele / Kolonlar`, yerleşik `Dışa Aktar ▾` (`Tüm kayıtları çıkar (N)` / `Seçili kayıtları çıkar (X)`, yalnız görünür kolonlar), `+ Yeni [Kayıt]`, Favori yıldızı. Favori asla başlığın üstünde ayrı satırda durmaz |
| Tema | Üst bardaki hızlı tema düğmesi (`ThemeToggle`) yalnızca **Açık Tema** ve **Koyu Tema** arasında geçiş yapar; `Sistem (Otomatik)` yalnızca `ThemeContext` ve `Ayarlar → Görünüm ve Erişilebilirlik` sayfasında opsiyoneldir |
| Filtre / kolon | Sağdan açılan `ErpFilterColumnDrawer` (CoreUI `COffcanvas placement="end"`). Görünür kolonlar `localStorage`'da kalıcı. Aktif filtreler tablo üstünde silinebilir chip |
| Tablo & seçim | Beyaz `CCard` içinde arama kutusu, üst toolbar sağında sayfa bazlı **Kolonlar** düzenleme menüsü (`storageKey` bazlı kalıcı, varsayılan tüm kolonlar görünür), sabit `40px` checkbox sütunu + başlıkta **Tümünü Seç** (sayfa/filtre değişince sıfırlanır), `overflow-x: auto` + `white-space: nowrap` yatay kaydırılabilir `CTable`, sağda sabit `48px` (`position: sticky; right: 0`) `...` sütunu ve altta `ErpPaginationBar`. **Satıra (`<tr>`) tıklayınca kayıt açılmaz** (`cursor: default`). Seçime bağlı toplu işlem (ör. etiket, barkod) `selectionActions` / `onSelectionChange` ile yerleşik seçimi kullanır; sayfa kendi seçim sütununu veya `Tümünü Seç` düğmesini açmaz |
| Kolon sıralama / filtre | Tüm yerel DataGrid'lerde `ErpListColumn.sortValue` ile başlık sıralaması (artan → azalan → kapalı) ve `filter` (`text` ya da `select`) ile başlık altı inline filtre satırı standarttır. Sunucu sayfalamalı listede kapalı |
| Satır aksiyonu | Kayıtların `İncele`, `Değiştir`, `Onayla/Post`, `Sil` gibi tüm işlemleri yalnızca satırın sağındaki tek `...` menüsünden (`ErpRowActions`) açılır. Ayrı `Düzenle` veya çöp kutusu butonu yok |
| Satır içi form yasak | Tablonun üstüne `Kod / Ad / Ekle` gibi doğrudan form konmaz (eski `Depolar` ekranı örneği yasaktır) |
| Yeni / düzenle | Tüm `+ Yeni [Kayıt]` ve `İncele / Değiştir` formları `shared/components/coreui/ErpFormShell` ile açılır. `UiPreferencesContext` (`formDisplayMode`: `'page' | 'drawer'`, `shared/storage/preferences` → `form.displayMode`) tercihine göre tam sayfa veya sağdan `720px` `COffcanvas` olarak render edilir. Form ile geçmiş belgeler tablosu asla aynı ekranda alt alta durmaz |
| Form sekmeleri & aksiyon barı | Özel çok sekmeli kartlar (`Stok Kartı`) hariç tüm standart formlar 2 sabit sekme (`Genel Bilgiler`, `Detay Bilgiler`) kullanır. **Tam sayfa modunda solda dikey sekme, Drawer modunda üstte yatay sekme şeridi ve en fazla 2 sütunlu form grid'i** uygulanır. Altta sabit, sağa hizalı tek aksiyon barı bulunur: `Vazgeç` + tek ana `--cui-primary` `Kaydet` butonu (mor renk yasak); yazdırma / ek işlemler `Diğer ▾` menüsünde toplanır |
| Form ölçüsü | Input/select `size="sm"` (36–38px), orantılı butonlar; dosya alanı `CFormInput type="file" size="sm"` (ham tarayıcı butonu veya tam genişlik buton yok) |

## Doğrulama

`npx tsc --noEmit` + `npm run build` (dizin: `src/Web/ClientApp`). Çalıştırma: `npm start` → `http://localhost:5188/panel` (API `:5106` ayrı başlatılır; Docker kullanılmaz).
