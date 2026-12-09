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
| Yüzey izolasyonu | Vitrin `/`, müşteri hesabı `/hesabim/...`, bayi `/bayi`, panel `/panel` kimlikleri ayrıdır |

## Sabit sayfa şablonu (istisnasız)

Referans: **Stok Kartları Listesi** (`features/inventory/StockCardsPage.tsx`). Tüm ERP liste, kart ve fiş sayfaları `shared/components/coreui/ErpListView` ile bu şablona uyar.

| Bölge | Kural |
|---|---|
| Üst başlık barı | Solda ikon + başlık + tek satır açıklama. Sağda tek hizada: `Filtrele / Kolonlar`, `Dışa Aktar` (varsa), `+ Yeni [Kayıt]`, Favori yıldızı. Favori asla başlığın üstünde ayrı satırda durmaz |
| Filtre / kolon | Sağdan açılan `ErpFilterColumnDrawer` (CoreUI `COffcanvas placement="end"`). Görünür kolonlar `localStorage`'da kalıcı. Aktif filtreler tablo üstünde silinebilir chip |
| Tablo | Beyaz `CCard` içinde arama kutusu, dinamik kolonlu tıklanabilir `CTable`, altta `ErpPaginationBar` |
| Kolon sıralama / filtre | `ErpListColumn.sortValue` verilen kolon başlığa tıklayınca sıralanır (artan → azalan → kapalı); `filter` (`text` ya da `select`) başlığın altındaki filtre satırını açar. Referans: Müşteri / Tedarikçi listesi. Sunucu sayfalamalı listede kapalı |
| Satır aksiyonu | Her satırın sağında yalnızca tek `...` menüsü (`ErpRowActions`: `İncele`, `Değiştir`, `Onayla/Post`, `Sil`). Ayrı `Düzenle` veya çöp kutusu butonu yok |
| Satır içi form yasak | Tablonun üstüne `Kod / Ad / Ekle` gibi doğrudan form konmaz (eski `Depolar` ekranı örneği yasaktır) |
| Yeni / düzenle | Tüm `+ Yeni [Kayıt]` ve `İncele / Değiştir` formları `shared/components/coreui/ErpFormShell` ile açılır. `UiPreferencesContext` (`formDisplayMode`: `'page' | 'drawer'`, `shared/storage/preferences` → `form.displayMode`) tercihine göre tam sayfa veya sağdan `720px` `COffcanvas` olarak render edilir. Form ile geçmiş belgeler tablosu asla aynı ekranda alt alta durmaz |
| Form sekmeleri & aksiyon barı | Özel çok sekmeli kartlar (`Stok Kartı`) hariç tüm standart formlar solda dikey 2 sabit sekme (`Genel Bilgiler`, `Detay Bilgiler`) kullanır. Altta sabit, sağa hizalı tek aksiyon barı bulunur: `Vazgeç` + tek ana `--cui-primary` `Kaydet` butonu (mor renk yasak); yazdırma / ek işlemler `Diğer ▾` menüsünde toplanır |
| Form ölçüsü | Input/select `size="sm"` (36–38px), orantılı butonlar; dosya alanı `CFormInput type="file" size="sm"` (ham tarayıcı butonu veya tam genişlik buton yok) |

## Doğrulama

`npx tsc --noEmit` + `npm run build` (dizin: `src/Web/ClientApp`). Çalıştırma: `npm start` → `http://localhost:5188/panel` (API `:5106` ayrı başlatılır; Docker kullanılmaz).
