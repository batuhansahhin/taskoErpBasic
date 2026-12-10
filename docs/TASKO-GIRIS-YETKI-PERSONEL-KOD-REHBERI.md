# Tasko ERP — Giriş Ekranları, Yetki & Roller, Personel Sayfaları, Kurallar ve Kod Tanımları Rehberi

Bu doküman Tasko ERP'nin canlı kod tabanındaki (**`.NET 10 Clean Architecture + Aspire + React / TypeScript / CoreUI`**) tüm giriş ekranlarını, kimlik doğrulama akışlarını, RBAC yetki/rol mimarisini, personel yönetim ekranlarını, iş ve mimari kuralları ile kod/numaralandırma tanımlarını kaynak dosya referanslarıyla birlikte detaylı şekilde açıklar.

---

## İçindekiler
1. [Giriş Ekranları ve Kimlik Doğrulama Mimarisi](#1-giriş-ekranları-ve-kimlik-doğrulama-mimarisi)
2. [Yetki Sistemi, Kullanıcı Rolleri ve RBAC Matrisi](#2-yetki-sistemi-kullanıcı-rolleri-ve-rbac-matrisi)
3. [Personel Sayfaları ve Kullanıcı Yönetimi](#3-personel-sayfaları-ve-kullanıcı-yönetimi)
4. [Sistem, İş ve Mimari Kuralları](#4-sistem-iş-ve-mimari-kuralları)
5. [Kod Tanımları, Enum'lar, Numaralandırma ve Doğrulama Kuralları](#5-kod-tanımları-enumlar-numaralandırma-ve-doğrulama-kuralları)

---

## 1. Giriş Ekranları ve Kimlik Doğrulama Mimarisi

Tasko'da kimlik doğrulama **yüzey bazında tamamen izoledir**. ERP yönetim paneli (`/panel`), B2C müşteri vitrini (`/`, `/giris`, `/hesabim/*`) ve dış B2C entegrasyon uçları (`/api/b2c-integration/*`) birbirinden ayrı oturum/token mekanizmaları kullanır.

### 1.1. Kimlik Doğrulama Yüzeyleri Özeti

| Yüzey | Frontend Rota(ları) | Frontend Bileşen / API | Kimlik Mekanizması | Backend Uçları |
|---|---|---|---|---|
| **ERP Panel Girişi** | `/panel/login` *(eski `/login` buraya yönlenir)* | `components/api-authorization/LoginPage.tsx` + `features/auth/api/authApi.ts` | ASP.NET Core Identity **Application Cookie** (`useCookies=true`) | `POST /api/Users/login?useCookies=true` |
| **ERP Panel Kayıt** | **Kapalı.** `/panel/register` ve `/register` → `/panel/login` | — | Personeli Yönetici ekler (bkz. 3.1) | `POST /api/Users/register` → `404` |
| **İlk Giriş Parola Değişimi** | `/panel/parola-degistir` | `components/api-authorization/ChangePasswordPage.tsx` + `authApi.ts` | Identity Cookie + `tasko:must_change_password` claim | `POST /api/Staff/me/password` |
| **ERP Oturum Kontrol & Çıkış** | Tüm `/panel/*` rotaları | `AuthContext.tsx` + `ProtectedRoute.tsx` | Identity Cookie + `CurrentUser` (`IUser`) | `GET /api/Users/manage/info`, `GET /api/Staff/me`, `POST /api/Users/logout` |
| **B2C Vitrin Giriş / Üyelik** | `/giris` | `features/storefront/pages/AccountAuthPage.tsx` + `storefrontAccountApi.ts` | `Authorization: Bearer <token>` (ASP.NET Core DataProtection `Tasko.B2C.CustomerSession`) + `PortalUser` (`IPortalUser`) | `POST /api/storefront/auth/login`, `POST /api/storefront/auth/register` |
| **B2C Müşteri Hesabı** | `/hesabim/siparislerim`, `/hesabim/favoriler`, `/hesabim/adreslerim`, `/hesabim/profil` | `features/storefront/pages/Account*Page.tsx` | Bearer token + `[PortalAuthorize(PortalAudience.StorefrontCustomer)]` | `/api/storefront/account/*` |
| **B2C Dış Entegrasyon** | API only (UI yok) | — | `X-B2C-Api-Key` başlığı (**SHA-256 hash**, sabit zamanlı `CryptographicOperations.FixedTimeEquals`) | `POST /api/b2c-integration/sync-products`, `GET /api/b2c-integration/schema-info` |

---

### 1.2. ERP Panel Giriş Ekranı (`/panel/login`)

- **Kaynaklar:** `src/Web/ClientApp/src/components/api-authorization/LoginPage.tsx`, `AuthContext.tsx`, `ProtectedRoute.tsx`, `authApi.ts`, `src/Web/Endpoints/Users.cs`, `src/Infrastructure/DependencyInjection.cs`.
- **Akış:**
  1. Kullanıcı `email` ve `password` bilgilerini girer; `authApi.login()` çağrısı `POST /api/Users/login?useCookies=true` ucuna JSON gövdesiyle istek atar.
  2. Giriş başarılı olduğunda ASP.NET Core Identity `ApplicationScheme` cookie'sini set eder.
  3. `AuthContext`, hemen ardından `GET /api/Staff/me` ucunu çağırarak oturumdaki kullanıcının `email`, geçerli `roles` listesini (`Roles.All` içindekiler) ve `mustChangePassword` bayrağını state'e yükler.
  4. Yönlendirme: `mustChangePassword` ise `/panel/parola-degistir`; değilse `location.state.returnUrl` doluysa oraya, yoksa `/panel` (Genel Bakış) rotasına `replace: true` ile yönlendirilir.
  5. Hatalı kimlik bilgisinde form `aria-invalid` durumuna geçer ve `"E-posta veya parola hatalı."` mesajı gösterilir. Ekranda kayıt linki yoktur; hesabı olmayan kullanıcı yöneticisinden personel kaydı ister.
  6. **Şifremi unuttum** linki form içinde açıklama açar: parola e-postayla sıfırlanmaz; Yönetici Personel & Yetkiler ekranından geçici parola verir (bkz. 3.1).
- **Sayfa Yenileme / Oturum Koruma (`AuthProvider` + `ProtectedRoute`):**
  - Uygulama açılışında `AuthProvider` önce `GET /api/Users/manage/info` ile oturumun geçerliliğini doğrular; geçerliyse `isAuthenticated = true` yapar ve `GET /api/Staff/me` ile rolleri çeker.
  - `ProtectedRoute`, `isLoading === true` iken ekranı render etmez (`null` döner). `isAuthenticated === false` ise mevcut `location.pathname` değerini `state={{ returnUrl }}` olarak taşıyıp `/panel/login` rotasına yönlendirir. `mustChangePassword === true` ise `/panel/parola-degistir` rotasına yönlendirir.
- **Çıkış (`POST /api/Users/logout`):**
  - `Users.cs` içindeki `Logout` ucu `AuthorizationPolicies.Authenticated` ile korunur; `SignInManager<ApplicationUser>.SignOutAsync()` ile cookie'yi temizler.
  - Frontend'de `isAuthenticated`, `roles` ve `email` sıfırlanır.
- **API 401 / 403 Davranışı (`Infrastructure/DependencyInjection.cs`):**
  - `ConfigureApplicationCookie` içinde `OnRedirectToLogin` ve `OnRedirectToAccessDenied` olayları `ApiAwareRedirect` ile özelleştirilmiştir.
  - `/api` ile başlayan isteklerde login sayfasına HTTP `302` yönlendirmesi **yapılmaz**; oturum yoksa doğrudan **`401 Unauthorized`**, yetki/rol yetersizse doğrudan **`403 Forbidden`** döner.

---

### 1.3. Kapalı Kayıt ve İlk Giriş Parola Değişimi (Sprint 7.10–7.11)

- **Kayıt kapalı:** `Users.cs` içinde `MapIdentityApi<ApplicationUser>()` uçlarına eklenen filtre `/register` isteğini `404` ile reddeder. Frontend'de kayıt ekranı yoktur; `/panel/register` ve `/register` giriş ekranına yönlenir.
- **Personeli Yönetici ekler:** `POST /api/Staff` (bkz. 3.1) e-posta, geçici parola ve en az bir rolle hesap açar. Rolsüz hesap açılmaz.
- **Parola değişmeli bayrağı:** `ApplicationUser.MustChangePassword` (migration `RequireStaffPasswordChange`). Yönetici'nin açtığı her hesapta ve varsayılan `administrator@localhost` hesabında `true`'dur; migration mevcut veritabanındaki varsayılan yöneticiyi de işaretler.
- **Zorlama:**
  - `TaskoUserClaimsPrincipalFactory` bayrağı giriş çerezine `tasko:must_change_password` claim'i olarak yazar.
  - `PasswordChangeGate` (`src/Web/Infrastructure/PasswordChangeGate.cs`) bu claim'i taşıyan kullanıcının `/api` isteklerini `403 "Parolanızı değiştirmeniz gerekiyor."` ile keser. Açık kalanlar: `/api/Users/login`, `/api/Users/logout`, `/api/Staff/me` (ve altı), `/api/storefront`.
  - `POST /api/Staff/me/password` `{ currentPassword, newPassword }` parolayı değiştirir, bayrağı kaldırır ve `RefreshSignInAsync` ile çerezi yeniler. Hatalar Türkçedir (ör. "Mevcut parola hatalı."); yeni parola mevcutla aynı olamaz.
- **Testler:** `Seed:RequireAdminPasswordChange=false` yalnız test fabrikalarında verilir; zorunlu değişim `StaffAccessApiTests` içinde ayrıca doğrulanır.

---

### 1.4. B2C Vitrin Giriş / Üyelik Ekranı (`/giris`)

- **Kaynaklar:** `src/Web/ClientApp/src/features/storefront/pages/AccountAuthPage.tsx`, `storefrontAccountApi.ts`, `src/Infrastructure/Identity/PortalAccess.cs`, `src/Web/Services/PortalUser.cs`, `src/Application/Common/Behaviours/PortalAuthorizationBehaviour.cs`.
- **Ekran Yapısı:** Tek bileşen içinde `mode: 'login' | 'register'` geçişi sunar:
  - **Giriş Yap:** `E-posta` (`maxLength: 200`), `Şifre` (`minLength: 6`, `maxLength: 100`) → `POST /api/storefront/auth/login`.
  - **Üye Ol:** `Ad soyad` (zorunlu, `maxLength: 200`), `Telefon` (opsiyonel, `maxLength: 32`), `E-posta`, `Şifre` → `POST /api/storefront/auth/register`.
- **Token ve Oturum Mimarisi:**
  - Şifreler `PortalPasswordHasher` (`PasswordHasher<PortalPasswordHasher>`) ile hash'lenir; Identity `AspNetUsers` tablosuna yazılmaz.
  - Oturum token'ı `StorefrontCustomerSession` tarafından ASP.NET Core DataProtection (`Tasko.B2C.CustomerSession`) ile `"{customerId}|{expiresAt.UtcTicks}"` formatında şifrelenir. DataProtection anahtarları veritabanında saklanır (`PersistKeysToDbContext<ApplicationDbContext>`).
  - Frontend oturumu `storefront.session` tercih anahtarında saklar (`{ accessToken, customerId, fullName, email }`), `tasko-b2c-customer` olayı yayınlar ve korumalı isteklere `Authorization: Bearer <accessToken>` başlığı ekler.
  - Giriş/kayıt sonrası yerel favoriler sunucuyla birleştirilir (`syncFavoritesAfterAuth`) ve `/hesabim/siparislerim` rotasına yönlendirilir.
- **Backend Doğrulama (`PortalAuthorizationBehaviour`):**
  - `[PortalAuthorize(PortalAudience.StorefrontCustomer)]` taşıyan her MediatR isteğinde yalnızca Bearer token'ın geçerli olması yetmez; `StorefrontCustomers` tablosunda ilgili `customerId` kaydının hâlâ mevcut olduğu veritabanından kontrol edilir. Aksi durumda `UnauthorizedAccessException` (401) fırlatılır.
  - Portal request DTO'ları `CustomerId` alanı **taşımaz**; kimlik her zaman `IPortalUser.StorefrontCustomerIdOrNull` üzerinden okunur (IDOR koruması).

---

### 1.5. B2C Dış Entegrasyon Kimlik Doğrulaması (`/api/b2c-integration/*`)

- **Kaynaklar:** `src/Web/Endpoints/B2CIntegrationEndpoints.cs`, `src/Application/Sales/Storefront/B2CApiKeys.cs`.
- Endpoint grubu `AllowAnonymous()` ile açılır; kimlik doğrulama `X-B2C-Api-Key` HTTP başlığı üzerinden yapılır:
  - Anahtar üretimi: `RandomNumberGenerator.GetBytes(24)` → 48 karakter küçük harf hex (`B2CApiKeys.Generate()`).
  - Saklama: Düz anahtar yalnızca üretildiği an kullanıcıya gösterilir; veritabanında (`B2CIntegrationConfigs`) yalnızca `SHA-256` özeti (`ApiKeyHash`) ve son 4 karakteri (`••••••••XXXX` maskelemesi için) tutulur.
  - Karşılaştırma: Gelen anahtarın SHA-256 özeti, DB'deki özetlerle `CryptographicOperations.FixedTimeEquals` (sabit zamanlı karşılaştırma) ile doğrulanır. Eşleşmezse `401 Unauthorized` döner.

---

### 1.6. İlk Kurulum ve Varsayılan Seed Verileri

**Canlı ilk kurulum (Sprint 7.14, `src/Infrastructure/Data/ProductionBootstrap.cs`).** `Program.cs` her ortamda açılışta `BootstrapAsync()` çağırır. Şema hazır olmalıdır; canlıda migration'lar uygulama dışında uygulanır.

- Rolleri (`Roles.All`) eksikse oluşturur.
- Firma yoksa boş çekirdeği kurar: `001 — Firmam`, `MRK — Merkez Depo`, `000 — Kategorisiz Kartlar`. Demo kart, cari veya hediye dükkânı verisi üretmez.
- `Administrator` rolünde kimse yoksa `Bootstrap:AdminEmail` ve `Bootstrap:AdminPassword` ayarıyla bir Yönetici açar (`MustChangePassword = true`). İlk girişte parola değiştirilmeden panel API'si açılmaz.
- Ayar boşsa hesap açmaz ve uyarı loglar. Yönetici zaten varsa ayarı yok sayar; mevcut hesaplara ve parolalara dokunmaz.
- Ayar değerleri `appsettings.json` içinde boştur; canlıda ortam değişkeni (`Bootstrap__AdminEmail`, `Bootstrap__AdminPassword`) veya Key Vault ile verilir, ilk girişten sonra kaldırılabilir.
- Geliştirmede seed önce çalıştığı için bu adım hiçbir şey yapmaz.

**Geliştirme seed'i (`ApplicationDbContextInitialiser.cs`).**

`Program.cs` `InitialiseDatabaseAsync()` çağrısını **yalnız Development ortamında** yapar; canlıda seed çalışmaz, dolayısıyla demo cari ve demo stok oluşmaz. Geliştirmede (SQLite'ta `EnsureDeleted + EnsureCreated`, SQL Server'da `MigrateAsync`) ardından `TrySeedAsync()` şunları garanti eder:

- **Eski Sırların Şifrelenmesi:** `ProtectLegacySecretsAsync()` düz metin kalmış `MarketplaceCredentials` ve `EArchiveCredentials` kayıtlarını `ISecretProtector` ile idempotent şekilde şifreler.
- **Sistem Rolleri:** `Roles.All` içindeki 4 rol (`Administrator`, `StockClerk`, `Finance`, `B2CManager`) oluşturulur. Emekli edilen eski `Cashier` rolü varsa kullanıcılardan sökülüp veritabanından silinir.
- **Geliştirme Yönetici Hesabı:**
  - E-posta ve parola User Secrets'tan okunur: `Seed:AdminEmail`, `Seed:AdminPassword`. Repoda gerçek hesap ve parola tutulmaz.
    ```powershell
    dotnet user-secrets set "Seed:AdminEmail" "<e-posta>" --project src/Web
    dotnet user-secrets set "Seed:AdminPassword" "<parola>" --project src/Web
    ```
  - Ayarlı hesap parolası geliştirici tarafından seçildiği için ilk girişte parola değişimi istenmez.
  - Ayar ilk kez verildiğinde eski `administrator@localhost` hesabı bu e-postaya **taşınır** (aynı kullanıcı, rol ve kayıtlar; parola ayardaki olur). Ayarlı hesap zaten varsa parolasına dokunulmaz.
  - Ayar yoksa (ör. testler) varsayılan `administrator@localhost` / `Administrator1!` açılır ve `MustChangePassword = true` olur. Test fabrikaları `Seed:AdminEmail` ve `Seed:AdminPassword` değerlerini boşaltır; geliştiricinin User Secrets hesabı testlere sızmaz.
  - **Rol:** `Administrator`
- **Varsayılan Çekirdek Kayıtlar:**
  - Firma: `001 — Varsayılan Firma`
  - Depo: `MRK — Merkez Depo`
  - Kategoriler: `000 — Kategorisiz Kartlar`, `150 — Hammaddeler`, `150.01 — Kimyasal Hammaddeler` + hediye/demo kategorileri (`KUP`, `PEL`, `SET`)
  - Demo Cariler: `0000000001 — Demo Müşteri`, `0000000001 — Demo Tedarikçi`
  - B2C İzole Mağaza Seed'i: `B2CIsolatedStore.EnsureSeededAsync()`

---

## 2. Yetki Sistemi, Kullanıcı Rolleri ve RBAC Matrisi

### 2.1. Sistem Rolleri (`src/Domain/Constants/Roles.cs`)

```csharp
public abstract class Roles
{
    public const string Administrator = nameof(Administrator);
    public const string StockClerk    = nameof(StockClerk);
    public const string Finance       = nameof(Finance);
    public const string B2CManager    = nameof(B2CManager);

    public static readonly string[] All = [Administrator, StockClerk, Finance, B2CManager];
}
```

| Rol Kodu | Türkçe UI Etiketi | Yetki ve Sorumluluk Özeti |
|---|---|---|
| `Administrator` | **Yönetici** | Tüm modüller, firma tanımları, personel ve rol yetkilendirmesi, entegrasyon logları ve dev simülatör |
| `StockClerk` | **Stok** | Stok kartları, kategoriler, depolar, stok giriş/çıkış/devir/sayım/fire/iade fişleri, mağaza satışı, stok raporları, sipariş/paketleme okuma |
| `Finance` | **Finans** | Patron karar ekranı (Dashboard), müşteri/tedarikçi kartları, kasa, banka tanımları/hesapları, masraf kartları, finans fişleri, e-Arşiv, mağaza satışı, finans & stok raporları |
| `B2CManager` | **B2C** | B2C vitrin kataloğu, vitrin kategorileri, kuponlar, B2C sipariş/müşteri/ayar/entegrasyon yönetimi, pazaryeri bağlantıları, kampanyalar, kanal fiyatları, müşteri/tedarikçi okuma |

---

### 2.2. Üç Katmanlı Güvenlik Mimarisi

1. **Web Endpoint Katmanı (`src/Web/Endpoints/*.cs` + `AuthorizationPolicies.cs`):**
   - `AuthorizationPolicies.RoleSetPolicies()`, reflection ile `RoleSets` sınıfındaki tüm `const string` alanları otomatik olarak ASP.NET Core Authorization Policy olarak kaydeder (`policy.RequireRole(roles)`).
   - Ayrıca yalnızca oturum doğrulaması gereken uçlar için `AuthorizationPolicies.Authenticated` (`RequireAuthenticatedUser()`) politikası tanımlıdır.
   - Politikasız çıplak `RequireAuthorization()` kullanımı yasaktır.
2. **Application / MediatR Pipeline Katmanı (`AuthorizationBehaviour.cs`):**
   - Her ERP Command/Query sınıfı `[Authorize(Roles = RoleSets.X)]` özniteliği taşır (rolsüz `[Authorize]` sayısı **0**'dır; `RequestAuthorizationTests` mimari testi bunu zorunlu kılar).
   - `AuthorizationBehaviour`, `IUser.Id == null` ise `UnauthorizedAccessException` (401), kullanıcının `IUser.Roles` listesinde öznitelikteki rollerden en az biri yoksa `ForbiddenAccessException` (403) fırlatır.
   - Politika bazlı `[Authorize(Policy = "...")]` kontrolleri `IIdentityService.AuthorizeAsync` üzerinden yürütülür.
3. **Frontend Görünürlük & Menü Katmanı (`AuthContext.tsx` + `navigation.ts`):**
   - `canAccess(allowed)`: `allowed` tanımsız/boş ise `true`; kullanıcı `Administrator` ise her zaman `true`; aksi durumda `allowed.some(role => roles.includes(role))` döner.
   - `filterNavByRoles()` sol menü ağacını özyinelemeli olarak süzerek kullanıcının erişemeyeceği yaprakları ve tüm çocukları elenen üst grupları gizler.
   - *Not:* Frontend menü gizleme yalnızca UX içindir; gerçek güvenlik Endpoint + MediatR katmanlarında zorunlu kılınır.

---

### 2.3. Rol Kümeleri (`src/Application/Common/Security/RoleSets.cs`)

| Rol Kümesi (`RoleSets`) | Administrator | StockClerk | Finance | B2CManager | Kapsadığı Modül / İşlemler |
|---|:---:|:---:|:---:|:---:|---|
| `Admin` | ✔ | | | | Firma profili, personel listeleme ve rol atama |
| `AllStaff` | ✔ | ✔ | ✔ | ✔ | Paneldeki tüm personel rolleri |
| `Dashboard` | ✔ | | ✔ | | Patron karar ekranı (`GetOwnerDashboardQuery`) |
| `InventoryRead` | ✔ | ✔ | ✔ | ✔ | `AllStaff` ile aynı; stok kartı, kategori, depo, ürün arama (okuma) |
| `InventoryWrite` | ✔ | ✔ | | | Stok kartı, kategori, depo, ürün resmi, fiyat/tedarik/satış yeri yazma |
| `StockMovements` | ✔ | ✔ | | | Stok fişleri (devir, mal kabul, çıkış, transfer), sayım, fire, iade |
| `StockReports` | ✔ | ✔ | ✔ | | Stok ekstresi, envanter/maliyet değeri, stok hareket defteri |
| `PartiesRead` | ✔ | | ✔ | ✔ | Müşteri/tedarikçi kartları ve cari hareket listesi (okuma) |
| `PartiesWrite` | ✔ | | ✔ | | Müşteri/tedarikçi yazma, tahsilat, ödeme, açılış bakiyesi |
| `Finance` | ✔ | | ✔ | | Kasa, banka, banka hesabı, masraf kartı, finans fişleri, kasa kapanışı, e-Arşiv, finans raporları |
| `Channels` | ✔ | | | ✔ | Pazaryeri bağlantıları/eşleştirme/loglar, kanal fiyatları, kampanyalar, sipariş yazma, B2C vitrin yönetimi |
| `StoreSales` | ✔ | ✔ | ✔ | | Mağaza satış fişi (`StoreSale`) okuma, kaydetme, onaylama, silme |
| `OrdersRead` | ✔ | ✔ | | ✔ | Sipariş havuzu, pazaryeri siparişleri, paketleme etiketleri, sipariş Excel |
| `Authenticated` *(politika)* | oturum | oturum | oturum | oturum | `/api/Staff/me`, `/api/Staff/me/password`, `/api/Users/logout` |

---

### 2.4. Web API Endpoint Grupları ve Politikaları (`src/Web/Endpoints/*.cs`)

| Endpoint Sınıfı | Route Prefix | Grup / Uç Politikası |
|---|---|---|
| `CompanyProfile` | `/api/Company` | `RoleSets.Admin` |
| `Staff` | `/api/Staff` | Grup: `Authenticated` (`GET /me`, `POST /me/password`); `GET /`, `POST /` ve `PUT /{userId}/roles`: `RoleSets.Admin` |
| `Users` | `/api/Users` | `MapIdentityApi<ApplicationUser>()` (`/register` → `404`) + `POST /logout` (`Authenticated`) |
| `Dashboard` | `/api/Dashboard` | `RoleSets.Dashboard` |
| `StockCards`, `StockCategories`, `Categories`, `Products`, `Warehouses` | `/api/<Ad>` | `RoleSets.InventoryRead` *(yazma komutları MediatR'da `InventoryWrite`)* |
| `StockEntries`, `StockAdjustments` | `/api/<Ad>` | `RoleSets.StockMovements` |
| `StockLedger`, `Reports` | `/api/<Ad>` | `RoleSets.StockReports` *(finans raporları MediatR'da `Finance`)* |
| `Customers`, `Suppliers`, `PartyTransactions` | `/api/<Ad>` | `RoleSets.PartiesRead` *(yazma komutları MediatR'da `PartiesWrite`)* |
| `Banks`, `BankAccounts`, `CashAccounts`, `ExpenseCards`, `FinanceDocuments` | `/api/<Ad>` | `RoleSets.Finance` |
| `EArchiveInvoices` | `/api/e-archive-invoices` | `RoleSets.Finance` |
| `StoreSales` | `/api/StoreSales` | `RoleSets.StoreSales` |
| `B2CAdmin`, `Campaigns`, `ChannelPrices`, `MarketplaceMappings` | `/api/<Ad>` | `RoleSets.Channels` |
| `IntegrationLogs` | `/api/integration-logs` | `RoleSets.Channels` |
| `MarketplaceCredentials` | `/api/marketplace-credentials` | `RoleSets.Channels` |
| `Orders` | `/api/orders` | `RoleSets.OrdersRead` *(yazma komutları MediatR'da `Channels`)* |
| `MarketplaceOrders` | `/api/MarketplaceOrders` | `RoleSets.OrdersRead` |
| `PackingLabels` | `/api/packing-labels` | `RoleSets.OrdersRead` |
| `Storefront` | `/api/storefront` | `AllowAnonymous()` *(hesap uçları MediatR'da `[PortalAuthorize(StorefrontCustomer)]`)* |
| `B2CIntegrationEndpoints` | `/api/b2c-integration` | `AllowAnonymous()` + `X-B2C-Api-Key` (SHA-256 sabit zamanlı doğrulama) |
| `MockMarketplaces` | `/mock-marketplaces` | Yalnızca Development ortamında aktif |

---

### 2.5. Sol Menü (`src/Web/ClientApp/src/app/navigation.ts`) Rol Eşleşmesi

| Ana Grup | Alt Menü / Ekran | Rota | İzinli Roller |
|---|---|---|---|
| **Ana Sayfa** | Genel Bakış | `/panel` | `Administrator`, `Finance` *(diğer roller `/panel` açılışında karşılama mesajı görür)* |
| **Stok Yönetimi** | Stok Kartları, Kategoriler, Depolar | `/panel/stok/kartlar`, `/kategoriler`, `/depolar` | `Administrator`, `StockClerk` |
| **Stok Yönetimi** | Devir Girişi, Manuel Giriş, Sayım | `/panel/stok/devir-giris`, `/mal-kabul`, `/sayim` | `Administrator`, `StockClerk` |
| **Satış Kanalları → Mağaza** | Mağaza Satışı | `/panel/satis/magaza` | `Administrator`, `StockClerk`, `Finance` |
| **Satış Kanalları → Sipariş/Sevkiyat** | Gelen Siparişler, Paketle ve Etiket Bas | `/panel/pazaryeri/siparisler`, `/paketleme` | `Administrator`, `StockClerk`, `B2CManager` |
| **Satış Kanalları → Sipariş/Sevkiyat** | İade İşlemleri | `/panel/stok/iade` | `Administrator`, `StockClerk` *(müşteri seçimi `PartiesRead` ister; stok sorumlusu iadeyi müşterisiz kaydeder)* |
| **Satış Kanalları → Sipariş/Sevkiyat** | E-Faturalar | `/panel/finans/earsiv` | `Administrator`, `Finance` |
| **Satış Kanalları → Fiyat/Kampanya** | Fiyatlar ve Kâr | `/panel/stok/kanal-fiyatlari` | `Administrator`, `B2CManager` |
| **Satış Kanalları → Fiyat/Kampanya** | Kampanyalar | `/panel/stok/kampanyalar` | `Administrator`, `B2CManager` |
| **Satış Kanalları → B2C Vitrin** | Siparişler, Katalog, Kategoriler, Kuponlar, Taşıyıcılar, Müşteriler, Ayarlar, Sistem Parametreleri, Entegrasyon, Sorgular | `/panel/b2c/*` | `Administrator`, `B2CManager` |
| **Satış Kanalları → Pazaryeri** | Mağaza Bağlantıları | `/panel/pazaryeri/magazalar` | `Administrator`, `B2CManager` |
| **Satış Kanalları → Pazaryeri** | Ürünü Pazaryerine Bağla | `/panel/pazaryeri/esleme` | `Administrator`, `B2CManager` |
| **Satış Kanalları → Pazaryeri** | Pazaryeri Hakedişleri | `/panel/pazaryeri/hakedisler` | `Administrator`, `B2CManager`, `Finance` |
| **Satış Kanalları → Pazaryeri** | İşlem Kayıtları & Deneme Siparişi *(yalnızca Dev)* | `/panel/pazaryeri/servis-loglari`, `/simulator` | `Administrator` |
| **Finans Yönetimi** | Müşteri/Tedarikçi/Kasa/Banka Hesapları/Masraf Kartları, Finans Fişleri | `/panel/finans/*` | `Administrator`, `Finance` |
| **Raporlar → Stok** | Stok Hareket Listesi | `/panel/stok/defter` | `Administrator`, `StockClerk` |
| **Raporlar → Stok** | Stok Envanter ve Maliyet, Ürün Ekstresi | `/panel/raporlar/envanter`, `/ekstre` | `Administrator`, `StockClerk`, `Finance` |
| **Raporlar → Finans** | Cari Hareket Listesi, Cari Bakiye ve Ekstre, Satış ve Kârlılık | `/panel/finans/cari-hareketler`, `/raporlar/cari`, `/karlilik` | `Administrator`, `Finance` |
| **Temel Veriler & Ayarlar** | Şirket Bilgileri *(eski `/panel/firma` buraya yönlenir)* | `/panel/firma/sirket` | `Administrator` |
| **Temel Veriler & Ayarlar** | Kart Açma ve Fiş Kalıpları | `/panel/firma/kaliplar` | `Administrator` |
| **Temel Veriler & Ayarlar** | Görünüm ve Erişilebilirlik *(kişisel tercih, API çağırmaz)* | `/panel/ayarlar/gorunum` | Tüm personel |
| **Temel Veriler & Ayarlar** | **Personel & Yetkiler** | `/panel/ayarlar/kullanicilar` | `Administrator` |
| **Temel Veriler & Ayarlar** | Banka Tanımları | `/panel/finans/banka-kartlari` | `Administrator`, `Finance` |

**Kural (Sprint 7.9):** Menü öğesinin rolleri, ekranın açılışta çağırdığı API isteğinin rollerini aşamaz. `tests/Application.UnitTests/Architecture/MenuRoleAlignmentTests.cs` `navigation.ts`'i okuyup her yaprağı isteğin `[Authorize]` rolleriyle karşılaştırır; yeni menü öğesi testteki eşlemeye eklenmeden test geçmez.

---

## 3. Personel Sayfaları ve Kullanıcı Yönetimi

### 3.1. Sayfa, Rota ve API Sözleşmeleri

- **Frontend Ekranı:** `src/Web/ClientApp/src/features/staff/StaffUsersPage.tsx`
- **Rota:** `/panel/ayarlar/kullanicilar` *(Menü: `Temel Veriler & Ayarlar → Personel & Yetkiler`)*
- **Erişim Yetkisi:** Yalnızca `Administrator` (`RoleSets.Admin`).
- **Backend Endpoint Sınıfı:** `src/Web/Endpoints/Staff.cs`

| Metot & Uç | Politika | İstek / Yanıt DTO'su | Açıklama |
|---|---|---|---|
| `GET /api/Staff/me` | `Authenticated` | Yanıt: `StaffMeDto { Email, MustChangePassword, Roles }` | Aktif oturumdaki kullanıcının e-posta adresini, parola değişmeli bayrağını ve `Roles.All` ile filtrelenmiş alfabetik rol listesini döner. |
| `POST /api/Staff/me/password` | `Authenticated` | Gövde: `ChangeOwnPasswordRequest { CurrentPassword, NewPassword }` → `204` / `400` | Kendi parolasını değiştirir; `MustChangePassword` kalkar, çerez yenilenir. |
| `POST /api/Staff` | `RoleSets.Admin` | Gövde: `CreateStaffUserRequest { Email, TemporaryPassword, Roles }` → `201 StaffUserDto` / `400` | Personel açar (`MustChangePassword = true`). E-posta geçerli ve tekil, en az bir geçerli rol zorunlu. |
| `GET /api/Staff` | `RoleSets.Admin` | Yanıt: `StaffUserDto[] { Id, Email, Roles }` | Tüm `ApplicationUser` kayıtlarını e-posta sırasıyla (`OrderBy(Email)`) ve geçerli rolleriyle listeler. |
| `POST /api/Staff/{userId}/password` | `RoleSets.Admin` | Gövde: `ResetStaffPasswordRequest { TemporaryPassword }` → `204` / `404` / `400` | Şifremi unuttum akışı: geçici parola verir, `MustChangePassword = true` yapar ve güvenlik damgasını yeniler (açık oturumlar damga doğrulamasında düşer). Yönetici kendi hesabını sıfırlayamaz (`400`). |
| `PUT /api/Staff/{userId}/roles` | `RoleSets.Admin` | Gövde: `SetStaffRolesRequest { Roles: string[] }` → `204 NoContent` / `404 NotFound` / `400 BadRequest` | Kullanıcının rollerini günceller. |

### 3.2. Ekran Davranışı ve İş Kuralları (`StaffUsersPage.tsx`)

- **Liste Görünümü (`ErpListView`):**
  - `storageKey="staffUsers"`, `tableId="staff-users"`, `exportFileName="personel-yetkileri"`.
  - **Kolonlar:**
    - `E-posta` (`locked: true` — gizlenemez, metin filtresi ve sıralama destekli).
    - `Yetki Rolleri` (CoreUI `CBadge color="primary" shape="rounded-pill"`; rol yoksa `"Rol atanmamış"` metni).
  - Üst arama çubuğu Türkçe büyük/küçük harf duyarsız (`toLocaleLowerCase('tr-TR')`) şekilde hem e-posta hem de Türkçe rol etiketleri (`Yönetici`, `Stok`, `Finans`, `B2C`) içinde arama yapar.
  - Satıra tıklama kapalıdır; düzenleme yalnızca satır sonundaki `...` menüsündeki **Yetkileri Değiştir** aksiyonundan açılır.
  - Satır menüsünde **Parolayı Sıfırla** (giriş yapan Yönetici'nin kendi satırında yoktur): geçici parola girilir; personel ilk girişte yeni parolasını belirler.
  - Üst barda **+ Yeni Personel**: e-posta, geçici parola ve roller girilir; personel ilk girişte parolasını değiştirir. API çağrıları `features/staff/api/staffApi.ts` içindedir.
- **Yetki Düzenleme Formu (`ErpFormShell`):**
  - Kullanıcının `UiPreferencesContext.formDisplayMode` ayarına göre **Tam Sayfa (`page`)** veya **Yandan Panel (`drawer`)** olarak açılır.
  - **Genel Bilgiler Sekmesi:** 4 rolün checkbox listesi (`staff-role-Administrator`, `staff-role-StockClerk`, `staff-role-Finance`, `staff-role-B2CManager`) ve her rolün Türkçe kapsam açıklaması.
  - **Detay Bilgiler Sekmesi:** Rol değişikliklerinin kaydedildiği anda ilgili kullanıcının yeni oturum ve API yetki kontrollerine yansıyacağı bilgilendirmesi.
- **Backend Rol Güncelleme Kuralları (`Staff.SetRoles`):**
  - Kullanıcı bulunamazsa `404 NotFound` döner.
  - Gönderilen listede `Roles.All` dışında herhangi bir rol adı varsa `400 Bad Request ("Geçersiz rol.")` döner.
  - Tekrarlanan rol adları `Distinct(StringComparer.Ordinal)` ile temizlenir.
  - Mevcut rollerle istenen roller arasındaki fark hesaplanır; yalnızca çıkarılacaklar `RemoveFromRolesAsync`, eklenecekler `AddToRolesAsync` ile uygulanır.

---

## 4. Sistem, İş ve Mimari Kuralları

### 4.1. Ürün ve Kapsam Kilidi (`.cursor/rules/logo-lite-logic.mdc`, `cleanup-and-scope.mdc`, `AGENTS.md`)

- **Ürün Paketi:** **B2C + Pazaryeri + Basic ERP** çekirdeği *(Lite ayrı üründür; `docs/LITE-BACKLOG.md`)* (Stok, Müşteri, Tedarikçi, Kasa, Banka, Havale, Masraf, Cari Ekstre, Mağaza Satışı).
- **Tek Para Birimi:** Yalnızca **TL**.
- **Tek Firma Modeli:** Veritabanı kurulumu başına tek `Company` kaydı bulunur.
- **Tek Çekirdek (3'ü 1 Arada):** Mağaza, B2C vitrin ve Pazaryeri ayrı muhasebe tutmaz; tüm kanallar ERP çekirdeğine standart stok/cari/finans hareketi üretir.
- **Kapsam Dışı (Eklenmez):** B2B bayi portalı (`/bayi/*` doğrudan `/` vitrine yönlendirilir), yazar kasa/POS, döviz/kur farkı, çek/senet, teminat, ÖTV, tevkifat, konaklama vergisi, seri/lot takibi, alternatif birim çevrimi, ithalat/ihracat, fason, konsinye ve üretim fişleri.
- **B2C İzolasyonu:** Vitrin verileri izole tablolardan (`B2CProductListings`, `B2CCategorySettings`, `B2CIntegrationConfigs`, `B2CIntegrationLogs`) yönetilir; ERP ve müşteri oturumları asla karıştırılmaz.

### 4.2. Temel ERP İş Kuralları

1. **Kurulum Sırası:** Firma → Personel/Yetki → Stok Kategorisi & Kartı → Depo & Devir → Müşteri/Tedarikçi & Bakiyeleri → Kasa/Banka → İlk Alım → İlk Satış → E-Belge.
2. **Kategori Mirası:** Hiyerarşik kategori yapısı (`150` → `150.01`). Varsayılan kategori `000 — Kategorisiz Kartlar`. Kategori seçildiğinde kart tipi, birim ve KDV oranları stok kartı formuna ön değer olarak gelir.
3. **Varyant ve Fiyat Kuralı:** Varyantlar ayrı `StockCard` kaydı olarak açılır ve `ParentProductId` ile ana karta bağlanır. Kanal fiyatları `ProductChannelPrice` tablosunda tutulur.
4. **Hareket Görmüş Kartta Kilit:** Stok kartı, kasa kartı, banka hesabı, masraf kartı ve cari kart hareket gördüğünde kodu/tipi değiştirilemez ve silinemez; yalnızca pasife alınabilir. Hesabı olan banka tanımı silinemez.
5. **Stok Belgesi Motoru (`StockDocument` + `DocumentPostingRules`):**
   - Yeni stok fişi için asla yeni tablo/aggregate/form açılmaz; mevcut `StockDocument` + `DocumentPostingRules` yapısına yeni bir `StockDocumentType` değeri eklenir.
   - Stok fişleri doğrudan cari hareket üretmez (`AffectsCurrentAccount = false`); fatura/tahsilat etkileri `CurrentAccountLedgerEntry` ve `FinanceDocument` üzerinden ayrıca yazılır.
   - Hizmet kartları (`Service`) stok/maliyet tutmaz; yalnızca `StoreSale` (Mağaza Satış Fişi) satırına girebilir (`AllowsServiceLines`).
   - Belge koduna manuel `MG-` vb. önek gömülmez; hareket serisi kullanılır.
6. **Finans Belgesi Motoru (`FinanceDocument` + `FinancePostingRules`):**
   - Tüm finans fişleri tek `FinanceDocument` tablosunda ve tek kural tablosunda (`FinancePostingRules`) işlenir:
     - **Tahsilat (`Collection`):** Başlık Kasa Borç → Detay Cari Alacak *(dengeli)*
     - **Tediye (`Payment`):** Başlık Kasa Alacak → Detay Cari Borç *(dengeli)*
     - **Gelen Havale (`IncomingTransfer`):** Başlık Banka Borç → Detay Cari Alacak *(dengeli)*
     - **Gönderilen Havale (`OutgoingTransfer`):** Başlık Banka Alacak → Detay Cari Borç *(dengeli)*
     - **Virman (`Virement`):** Başlıksız; Cari/Kasa/Banka arası Borç = Alacak *(dengeli)*
     - **Cari Devir (`Opening`):** Başlıksız; Cari/Kasa/Banka açılış bakiyesi *(denge aranmaz)*
     - **Masraf Fişi (`Expense`):** Başlık Kasa/Banka/Tedarikçi Alacak → Detay Masraf Kartı Borç *(dengeli)*
7. **Mağaza & Vitrin Satışları:**
   - Mağaza satışında Nakit → Nakit Kasa, Kart → Banka (`Gelen Havale`), Veresiye → Müşteri Cari. Müşteri seçilmezse sistem kartı `Perakende Müşteri` kullanılır (silinemez, pasife alınamaz, veresiye kabul etmez).
   - Vitrin kart ödemesinde zaman aşımı (`CardPaymentExpiryWorker`) tamamlanmayan siparişi iptal eder, stok ve kuponu iade eder.

### 4.3. Teknik ve UI Standartları

- **Backend:** `.NET 10`, `Tasko.slnx` (`.sln` yok), Clean Architecture; yeni API uçları `src/Web/Endpoints/` altında `IEndpointGroup` olarak yazılır (Controller yok), iş mantığı Application katmanındadır.
- **OpenAPI / Client:** `web-api-client.ts` ve `wwwroot/openapi/v1.json` elle kalıcı patch edilmez; frontend çağrıları `features/<modül>/api/*Api.ts` + `httpClient.ts` üzerinden yapılır.
- **Enum Kuralı:** `StockDocumentType` ve `FinanceDocumentType` sayısal değerleri asla kaydırılmaz; yeni tipler explicit sayıyla sona eklenir.
- **UI Standartları:**
  - Tüm `/panel` liste sayfaları `ErpListView` kullanır (satır tıklaması kapalı, aksiyonlar `...` menüsünden, kolon seçici, inline filtreleme, Excel dışa aktarma).
  - Tüm `/panel` formları `ErpFormShell` kullanır (`page` / `drawer` modu destekli).
  - Geliştirme ortamında UI Vite `:5188` üzerinden (`/api` proxy → `:5106`) çalışır.

---

## 5. Kod Tanımları, Enum'lar, Numaralandırma ve Doğrulama Kuralları

### 5.1. Kart Kod Üretim Kuralları

| Kart Türü | Kaynak Sınıf | Format | Örnekler | Kural |
|---|---|---|---|---|
| **Stok Kartı** | `StockCardCodes.Format` | `{KategoriKodu}-{0000}` | `000-0001`, `150.01-0001`, `KUP-0001` | Kategori kodu zorunlu; kategori bazında 4 haneli sıra (`NumberSequence: "StockCard:{Kat}"`), sıra 1'den başlar |
| **Müşteri Kartı** | `PartyCodes.Format` / `NumberSeriesCatalog` | `0000000000` (10 hane, öneksiz) | `0000000001` | İlk oluşturmada değiştirilebilir; hareket görünce kilitlenir |
| **Tedarikçi Kartı** | `PartyCodes.Format` / `NumberSeriesCatalog` | `0000000000` (10 hane, öneksiz) | `0000000001` | İlk oluşturmada değiştirilebilir; hareket görünce kilitlenir |
| **Kasa Kartı** | `NumberSeriesCatalog ("CashAccount")` | `0000000000` (10 hane, öneksiz) | `0000000001` | Varsayılan kategori `100.01` |
| **Banka Tanımı** | `NumberSeriesCatalog ("Bank")` | `BNK-{0000}` | `BNK-0001` | Banka kurumu + opsiyonel tekil SWIFT/BIC |
| **Banka Hesabı** | `NumberSeriesCatalog ("BankAccount")` | `102.01-{0000}` | `102.01-0001` | IBAN zorunlu ve firma içinde tekil |
| **Masraf Kartı** | `NumberSeriesCatalog ("ExpenseCard")` | `770-{0000}` | `770-0001` | Miktar takibi yapmaz; yalnızca masraf fişinde kullanılır |

### 5.2. Standart Kategori Kodları (Ön Değerler)

| Kategori Kodu | Kullanım Alanı |
|---|---|
| `000` | Kategorisiz Kartlar (varsayılan stok kategorisi) |
| `100.01` | Kasa Kartları (Nakit / Şirket Kredi Kartı) |
| `102` / `102.01` / `102.02` | Banka Hesapları (varsayılan seri öneki `102.01`) |
| `120.01` | Müşteri Kartları (varsayılan cari kategorisi) |
| `150` / `150.01` | Hammaddeler / Kimyasal Hammaddeler (örnek hiyerarşi) |
| `320.01` | Tedarikçi Kartları (varsayılan cari kategorisi) |
| `760` / `770` / `780` | Gelir / Gider / Masraf Kartları (varsayılan seri öneki `770`) |
| `KUP`, `PEL`, `SET` | Hediye/Vitrin demo seed kategorileri (Kupalar, Peluş Oyuncaklar, Hediye Setleri) |

### 5.3. Stok Belgesi Enum & Önek Tanımları (`StockDocumentType.cs`, `DocumentPostingRules.cs`)

| Sayısal Değer | `StockDocumentType` | Önek | `StockSign` | `AffectsCurrentAccount` | Açıklama |
|:---:|---|:---:|:---:|:---:|---|
| `1` | `ManualEntry` | `MG` | `+1` | `false` | Manuel Giriş / Mal Kabul |
| *(`2`)* | *(Emekli `PosSale`)* | — | — | — | *Bilinçli boş bırakılır; değerler kaydırılmaz* |
| `3` | `ReturnIn` | `IG` | `+1` | `false` | İade Girişi |
| `4` | `WasteOut` | `FR` | `-1` | `false` | Fire Çıkışı |
| `5` | `CountDiff` | `SY` | `0` *(satır bazlı ±1)* | `false` | Sayım Farkı Fişi |
| `6` | `MarketplaceSale` | `PZ` | `-1` | `false` | Pazaryeri / B2C Satış Belgesi |
| `7` | `B2BSale` | `BB` | `-1` | `false` | *(Eski enum değeri — korunur, kaydırılmaz)* |
| `8` | `OpeningEntry` | `DV` | `+1` | `false` | Devir Girişi |
| `9` | `Transfer` | `TR` | `-1` *(kaynak -1, hedef +1)* | `false` | Depolar Arası Transfer |
| `10` | `ManualOut` | `MC` | `-1` | `false` | Manuel Çıkış |
| `11` | `InternalConsumption` | `SR` | `-1` | `false` | İşletme İçi Sarf |
| `12` | `OtherIn` | `DG` | `+1` | `false` | Diğer Giriş |
| `13` | `OtherOut` | `DC` | `-1` | `false` | Diğer Çıkış |
| `14` | `StoreSale` | `SF` | `-1` | `false` | Mağaza Satış Fişi *(hizmet satırına izin veren tek tip)* |

### 5.4. Finans Belgesi Enum & İşleme Kuralları (`FinanceDocumentType.cs`, `FinancePostingRules.cs`)

| Sayısal Değer | `FinanceDocumentType` | Seri Anahtarı | Başlık Hesap Türü & Tarafı | Detay Hesap Türleri | Denge Zorunlu mu? |
|:---:|---|---|---|---|:---:|
| `1` | `Collection` (Tahsilat) | `Collection` (`TH`) | `Cash` → `Debit` (Borç) | `Customer`, `Supplier` | Evet |
| `2` | `Payment` (Tediye) | `SupplierPayment` (`OD`) | `Cash` → `Credit` (Alacak) | `Customer`, `Supplier` | Evet |
| `3` | `IncomingTransfer` (Gelen Havale) | `BankIn` (`GH`) | `Bank` → `Debit` (Borç) | `Customer`, `Supplier` | Evet |
| `4` | `OutgoingTransfer` (Gönderilen Havale) | `BankOut` (`OH`) | `Bank` → `Credit` (Alacak) | `Customer`, `Supplier` | Evet |
| `5` | `Virement` (Virman) | `Virement` (`VR`) | *(Başlıksız)* | `Customer`, `Supplier`, `Cash`, `Bank` | Evet |
| `6` | `Opening` (Cari Devir) | `OpeningBalance` (`CD`) | *(Başlıksız)* | `Customer`, `Supplier`, `Cash`, `Bank` | Hayır |
| `7` | `Expense` (Masraf Fişi) | `Expense` (`MF`) | `Cash`, `Bank`, `Supplier` → `Credit` (Alacak) | `Expense` | Evet |

### 5.5. Numara Serisi Kataloğu (`NumberSeriesCatalog.Defaults`)

Format kuralı: `digits` 1–10 arası, `number` ≥ 1. Önek boşsa `number.PadLeft(digits, '0')`, doluysa `{Prefix}-{number.PadLeft(digits, '0')}`.

| Seri Anahtarı (`Key`) | Başlık | Önek (`Prefix`) | Hane (`Digits`) | Örnek Kod |
|---|---|:---:|:---:|---|
| `Customer` | Müşteri kartı | *(boş)* | 10 | `0000000001` |
| `Supplier` | Tedarikçi kartı | *(boş)* | 10 | `0000000001` |
| `CashAccount` | Kasa kartı | *(boş)* | 10 | `0000000001` |
| `Bank` | Banka kartı | `BNK` | 4 | `BNK-0001` |
| `BankAccount` | Banka hesabı | `102.01` | 4 | `102.01-0001` |
| `ExpenseCard` | Masraf kartı | `770` | 4 | `770-0001` |
| `OpeningBalance` | Cari devir | `CD` | 6 | `CD-000001` |
| `Collection` | Tahsilat | `TH` | 6 | `TH-000001` |
| `SupplierPayment` | Tedarikçi ödeme | `OD` | 6 | `OD-000001` |
| `BankOpening` | Banka açılış | `BD` | 6 | `BD-000001` |
| `BankIn` | Gelen havale | `GH` | 6 | `GH-000001` |
| `BankOut` | Gönderilen havale | `OH` | 6 | `OH-000001` |
| `Virement` | Virman | `VR` | 6 | `VR-000001` |
| `Expense` | Masraf fişi | `MF` | 6 | `MF-000001` |

### 5.6. Kimlik ve Finansal Kod Doğrulama Kuralları (`PartyIdentityRules.cs`, `SwiftRules.cs`)

- **VKN (`IsValidVkn`):** Tam 10 ASCII rakam + GİB ağırlıklı mod-10 kontrol hanesi algoritması.
- **TCKN (`IsValidTckn`):** Tam 11 ASCII rakam, ilk hane `0` olamaz; 10. hane `((tekler * 7 - çiftler) mod 10)` ve 11. hane `(ilk 10 hane toplamı mod 10)` doğrulanır.
- **IBAN (`IsValidIban` / `NormalizeIban`):** Tüm boşluklar temizlenip büyük harfe çevrilir; `TR` + 24 ASCII rakam (toplam 26 karakter) ve **`mod-97 = 1`** kontrolünden geçer. Banka hesaplarında firma içinde tekildir.
- **SWIFT / BIC (`SwiftRules.IsValid`):** Boşluklar temizlenip büyük harfe çevrilir; `^[A-Z]{6}[A-Z0-9]{2}([A-Z0-9]{3})?$` desenine uyar (4 harf banka + 2 harf ülke + 2 karakter yer + opsiyonel 3 karakter şube = **8 veya 11 karakter**). Firma içinde tekildir.
