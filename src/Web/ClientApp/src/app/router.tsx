import type { ReactNode } from 'react';
import { Navigate, Route, Routes, useLocation } from 'react-router-dom';
import { LoginPage } from '../components/api-authorization/LoginPage';
import { ChangePasswordPage } from '../components/api-authorization/ChangePasswordPage';
import { ProtectedRoute } from '../components/api-authorization/ProtectedRoute';
import { DashboardPage } from '../features/dashboard/DashboardPage';
import { AppearancePage } from '../features/company/AppearancePage';
import { CompanySetupPage } from '../features/company/CompanySetupPage';
import { SystemLogsPage } from '../features/system-logs/SystemLogsPage';
import { MigrationCheckPage } from '../features/setup/MigrationCheckPage';
import { CompanySeriesPage } from '../features/company/CompanySeriesPage';
import { PartyCardsPage } from '../features/finance/PartyCardsPage';
import { PartyTransactionsPage } from '../features/finance/PartyTransactionsPage';
import { CategoriesPage } from '../features/inventory/CategoriesPage';
import { GoodsReceiptPage } from '../features/inventory/GoodsReceiptPage';
import { StockCardsPage } from '../features/inventory/StockCardsPage';
import { StockLedgerPage } from '../features/inventory/StockLedgerPage';
import { WarehousesPage } from '../features/inventory/WarehousesPage';
import { AccountAddressesPage } from '../features/storefront/pages/AccountAddressesPage';
import { AccountAuthPage } from '../features/storefront/pages/AccountAuthPage';
import { AccountFavoritesPage } from '../features/storefront/pages/AccountFavoritesPage';
import { AccountOrdersPage } from '../features/storefront/pages/AccountOrdersPage';
import { AccountProfilePage } from '../features/storefront/pages/AccountProfilePage';
import { CatalogPage } from '../features/storefront/pages/CatalogPage';
import { CardPaymentResultPage } from '../features/storefront/pages/CardPaymentResultPage';
import { CheckoutPage } from '../features/storefront/pages/CheckoutPage';
import { OrderConfirmationPage } from '../features/storefront/pages/OrderConfirmationPage';
import { OrderTrackingPage } from '../features/storefront/pages/OrderTrackingPage';
import { ProductPage } from '../features/storefront/pages/ProductPage';
import { StorefrontLegalPage } from '../features/storefront/pages/StorefrontLegalPage';
import { StockCountPage } from '../features/inventory/StockCountPage';
import { CustomerReportPage, InventoryReportPage, SalesProfitPage, StockExtractPage } from '../features/reports/ReportPages';
import { BankAccountsPage } from '../features/finance/BankAccountsPage';
import { BanksPage } from '../features/finance/BanksPage';
import { CashAccountsPage } from '../features/finance/CashAccountsPage';
import { ExpenseCardsPage } from '../features/finance/ExpenseCardsPage';
import { FinanceDocumentsPage } from '../features/finance/FinanceDocumentsPage';
import { EArchivePoolPage } from '../features/finance/EArchivePoolPage';
import { StoreSalesPage } from '../features/sales/StoreSalesPage';
import { CampaignsCouponsPage } from '../features/campaigns/CampaignsCouponsPage';
import { ChannelPricesPage } from '../features/inventory/ChannelPricesPage';
import { ReturnProcessingPage } from '../features/inventory/ReturnProcessingPage';
import { IntegrationLogsPage } from '../features/marketplaces/IntegrationLogsPage';
import { MarketplaceSettlementsPage } from '../features/marketplaces/MarketplaceSettlementsPage';
import { MarketplaceCredentialsPage } from '../features/marketplaces/MarketplaceCredentialsPage';
import { MarketplaceMappingsPage } from '../features/marketplaces/MarketplaceMappingsPage';
import { IncomingOrdersPage } from '../features/marketplaces/IncomingOrdersPage';
import { MockSimulatorPage } from '../features/marketplaces/MockSimulatorPage';
import { PackingLabelsPage } from '../features/marketplaces/PackingLabelsPage';
import { B2CCarriersPage } from '../features/b2c-admin/B2CCarriersPage';
import { B2CCatalogPage } from '../features/b2c-admin/B2CCatalogPage';
import { B2CCustomersPage } from '../features/b2c-admin/B2CCustomersPage';
import { B2CIntegrationPage } from '../features/b2c-admin/pages/B2CIntegrationPage';
import { B2CIntegrationQueriesPage } from '../features/b2c-admin/pages/B2CIntegrationQueriesPage';
import { B2CSettingsPage } from '../features/b2c-admin/pages/B2CSettingsPage';
import { B2CSystemParametersPage } from '../features/b2c-admin/pages/B2CSystemParametersPage';
import { B2CStorefrontCategoriesPage } from '../features/b2c-admin/B2CStorefrontCategoriesPage';
import { StaffManagementPage } from '../features/staff/StaffManagementPage';
import { fromLegacyMagaza, panelPath, toPanelFromLegacy } from './surfaces';

function guard(page: ReactNode) {
  return <ProtectedRoute>{page}</ProtectedRoute>;
}

function MagazaLegacyRedirect() {
  const { pathname, search } = useLocation();
  return <Navigate to={`${fromLegacyMagaza(pathname)}${search}`} replace />;
}

function LegacyPanelRedirect() {
  const { pathname, search } = useLocation();
  const next = toPanelFromLegacy(pathname);
  if (!next) return <Navigate to="/" replace />;
  return <Navigate to={`${next}${search}`} replace />;
}

export function AppRouter() {
  return (
    <Routes>
      {/* B2C storefront at root */}
      <Route index element={<CatalogPage />} />
      <Route path="/urun/:slug" element={<ProductPage />} />
      <Route path="/odeme" element={<CheckoutPage />} />
      <Route path="/odeme/kart-sonuc" element={<CardPaymentResultPage />} />
      <Route path="/siparis-takip" element={<OrderTrackingPage />} />
      <Route path="/siparis/:documentNo" element={<OrderConfirmationPage />} />
      <Route path="/giris" element={<AccountAuthPage />} />
      <Route path="/hesabim/siparislerim" element={<AccountOrdersPage />} />
      <Route path="/hesabim/favoriler" element={<AccountFavoritesPage />} />
      <Route path="/hesabim/adreslerim" element={<AccountAddressesPage />} />
      <Route path="/hesabim/profil" element={<AccountProfilePage />} />
      <Route path="/bilgi/:slug" element={<StorefrontLegalPage />} />

      {/* ERP and sales channel screens under /panel */}
      <Route path={panelPath()} element={guard(<DashboardPage />)} />
      <Route path={panelPath('/firma')} element={<Navigate to={panelPath('/ayarlar/sirket')} replace />} />
      <Route path={panelPath('/ayarlar/sirket')} element={guard(<CompanySetupPage />)} />
      <Route path={panelPath('/ayarlar/sistem-kayitlari')} element={guard(<SystemLogsPage />)} />
      <Route path={panelPath('/firma/sirket')} element={<Navigate to={panelPath('/ayarlar/sirket')} replace />} />
      <Route path={panelPath('/ayarlar/kurulum')} element={<Navigate to={panelPath('/ayarlar/sirket?sekme=kurulum')} replace />} />
      <Route path={panelPath('/ayarlar/goc-dogrulama')} element={guard(<MigrationCheckPage />)} />
      <Route path={panelPath('/firma/kart-acma')} element={guard(<CompanySeriesPage kind="card" />)} />
      <Route path={panelPath('/firma/fis-kaliplari')} element={guard(<CompanySeriesPage kind="document" />)} />
      <Route path={panelPath('/firma/kaliplar')} element={<Navigate to={panelPath('/firma/kart-acma')} replace />} />
      <Route path={panelPath('/ayarlar/gorunum')} element={guard(<AppearancePage />)} />
      <Route path={panelPath('/ayarlar/kullanicilar')} element={guard(<StaffManagementPage />)} />
      <Route path={panelPath('/stok/kategoriler')} element={guard(<CategoriesPage />)} />
      <Route path={panelPath('/stok/kartlar')} element={guard(<StockCardsPage />)} />
      <Route path={panelPath('/stok/defter')} element={guard(<StockLedgerPage />)} />
      <Route path={panelPath('/stok/depolar')} element={guard(<WarehousesPage />)} />
      <Route path={panelPath('/stok/devir-giris')} element={guard(<GoodsReceiptPage initialType="OpeningEntry" />)} />
      <Route path={panelPath('/stok/mal-kabul')} element={guard(<GoodsReceiptPage initialType="ManualEntry" />)} />
      <Route path={panelPath('/stok/manuel-cikis')} element={<Navigate to={panelPath('/stok/mal-kabul')} replace />} />
      <Route path={panelPath('/stok/transfer')} element={<Navigate to={panelPath('/stok/mal-kabul')} replace />} />
      <Route path={panelPath('/stok/fire')} element={<Navigate to={panelPath('/stok/mal-kabul')} replace />} />
      <Route path={panelPath('/stok/sayim')} element={guard(<StockCountPage />)} />
      <Route path={panelPath('/finans/musteriler')} element={guard(<PartyCardsPage title="Müşteri Kartları" resource="Customers" />)} />
      <Route path={panelPath('/finans/tedarikciler')} element={guard(<PartyCardsPage title="Tedarikçi Kartları" resource="Suppliers" />)} />
      <Route path={panelPath('/finans/cari-hareketler')} element={guard(<PartyTransactionsPage />)} />
      <Route path={panelPath('/finans/kasalar')} element={guard(<CashAccountsPage />)} />
      <Route path={panelPath('/finans/masraf-kartlari')} element={guard(<ExpenseCardsPage />)} />
      <Route path={panelPath('/finans/fisler')} element={guard(<FinanceDocumentsPage />)} />
      <Route path={panelPath('/satis/magaza')} element={guard(<StoreSalesPage />)} />
      <Route path={panelPath('/finans/banka-kartlari')} element={guard(<BanksPage />)} />
      <Route path={panelPath('/finans/bankalar')} element={guard(<BankAccountsPage />)} />
      <Route path={panelPath('/raporlar/ekstre')} element={guard(<StockExtractPage />)} />
      <Route path={panelPath('/raporlar/envanter')} element={guard(<InventoryReportPage />)} />
      <Route path={panelPath('/raporlar/cari')} element={guard(<CustomerReportPage />)} />
      <Route path={panelPath('/raporlar/karlilik')} element={guard(<SalesProfitPage />)} />
      <Route path={panelPath('/finans/gun-sonu')} element={<Navigate to={panelPath('/finans/kasalar')} replace />} />
      <Route path={panelPath('/finans/earsiv')} element={guard(<EArchivePoolPage />)} />
      <Route path={panelPath('/stok/kanal-fiyatlari')} element={guard(<ChannelPricesPage />)} />
      <Route path={panelPath('/b2c/kampanyalar')} element={guard(<CampaignsCouponsPage />)} />
      <Route path={panelPath('/stok/kampanyalar')} element={<Navigate to={panelPath('/b2c/kampanyalar')} replace />} />
      <Route path={panelPath('/stok/iade')} element={guard(<ReturnProcessingPage />)} />
      <Route path={panelPath('/pazaryeri/siparisler')} element={guard(<IncomingOrdersPage />)} />
      <Route path={panelPath('/pazaryeri/paketleme')} element={guard(<PackingLabelsPage />)} />
      <Route path={panelPath('/pazaryeri/esleme')} element={guard(<MarketplaceMappingsPage />)} />
      <Route path={panelPath('/pazaryeri/magazalar')} element={guard(<MarketplaceCredentialsPage />)} />
      <Route path={panelPath('/pazaryeri/servis-loglari')} element={guard(<IntegrationLogsPage />)} />
      <Route path={panelPath('/pazaryeri/hakedisler')} element={guard(<MarketplaceSettlementsPage />)} />
      <Route path={panelPath('/pazaryeri/simulator')} element={guard(<MockSimulatorPage />)} />
      <Route path={panelPath('/b2c/ayarlar')} element={guard(<B2CSettingsPage />)} />
      <Route path={panelPath('/b2c/katalog')} element={guard(<B2CCatalogPage />)} />
      <Route path={panelPath('/b2c/kategoriler')} element={guard(<B2CStorefrontCategoriesPage />)} />
      <Route path={panelPath('/b2c/entegrasyon')} element={guard(<B2CIntegrationPage />)} />
      <Route path={panelPath('/b2c/sorgular')} element={guard(<B2CIntegrationQueriesPage />)} />
      <Route path={panelPath('/b2c/parametreler')} element={guard(<B2CSystemParametersPage />)} />
      <Route path={panelPath('/b2c/musteriler')} element={guard(<B2CCustomersPage />)} />
      <Route path={panelPath('/b2c/siparisler')} element={<Navigate to={panelPath('/pazaryeri/siparisler?sekme=vitrin')} replace />} />
      <Route path={panelPath('/b2c/kuponlar')} element={<Navigate to={panelPath('/b2c/kampanyalar?sekme=kuponlar')} replace />} />
      <Route path={panelPath('/b2c/tasiyicilar')} element={guard(<B2CCarriersPage />)} />
      <Route path={panelPath('/login')} element={<LoginPage />} />
      <Route path={panelPath('/parola-degistir')} element={<ChangePasswordPage />} />
      <Route path={panelPath('/register')} element={<Navigate to={panelPath('/login')} replace />} />

      {/* Panel-internal aliases & fallback */}
      <Route path={panelPath('/stok/manuel-giris')} element={<Navigate to={panelPath('/stok/mal-kabul')} replace />} />
      <Route path={panelPath('/stok/barkod-esleme')} element={<Navigate to={panelPath('/pazaryeri/esleme')} replace />} />
      <Route path={panelPath('/stok/fire-iade-sayim')} element={<Navigate to={panelPath('/stok/mal-kabul')} replace />} />
      <Route path={panelPath('/kasa/gun-sonu')} element={<Navigate to={panelPath('/finans/kasalar')} replace />} />
      <Route path={panelPath('/pazaryeri/ayarlar')} element={<Navigate to={panelPath('/pazaryeri/magazalar')} replace />} />
      <Route path={panelPath('/ayarlar/pazaryeri')} element={<Navigate to={panelPath('/pazaryeri/magazalar')} replace />} />
      <Route path={panelPath('/ayarlar/servis-loglari')} element={<Navigate to={panelPath('/pazaryeri/servis-loglari')} replace />} />
      <Route path={panelPath('/stok/diger-giris')} element={<Navigate to={panelPath('/stok/mal-kabul')} replace />} />
      <Route path={panelPath('/stok/sarf-cikis')} element={<Navigate to={panelPath('/stok/mal-kabul')} replace />} />
      <Route path={panelPath('/stok/diger-cikis')} element={<Navigate to={panelPath('/stok/mal-kabul')} replace />} />
      <Route path={panelPath('/*')} element={<Navigate to={panelPath()} replace />} />

      {/* Legacy redirects */}
      <Route path="/bayi/*" element={<Navigate to="/" replace />} />
      <Route path="/magaza" element={<MagazaLegacyRedirect />} />
      <Route path="/magaza/*" element={<MagazaLegacyRedirect />} />
      <Route path="/login" element={<Navigate to={panelPath('/login')} replace />} />
      <Route path="/register" element={<Navigate to={panelPath('/login')} replace />} />
      <Route path="/firma" element={<LegacyPanelRedirect />} />
      <Route path="/firma/*" element={<LegacyPanelRedirect />} />
      <Route path="/stok/*" element={<LegacyPanelRedirect />} />
      <Route path="/finans/*" element={<LegacyPanelRedirect />} />
      <Route path="/raporlar/*" element={<LegacyPanelRedirect />} />
      <Route path="/ayarlar/*" element={<LegacyPanelRedirect />} />
      <Route path="/pazaryeri/*" element={<LegacyPanelRedirect />} />
      <Route path="/b2c/*" element={<LegacyPanelRedirect />} />
    </Routes>
  );
}
