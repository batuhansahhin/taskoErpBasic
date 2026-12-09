import type { ReactNode } from 'react';
import { Navigate, Route, Routes, useLocation } from 'react-router-dom';
import { LoginPage } from '../components/api-authorization/LoginPage';
import { RegisterPage } from '../components/api-authorization/RegisterPage';
import { ProtectedRoute } from '../components/api-authorization/ProtectedRoute';
import { DashboardPage } from '../features/dashboard/DashboardPage';
import { CompanyProfilePage } from '../features/company/CompanyProfilePage';
import { PartyCardsPage } from '../features/finance/PartyCardsPage';
import { PartyTransactionsPage } from '../features/finance/PartyTransactionsPage';
import { CategoriesPage } from '../features/inventory/CategoriesPage';
import { PriceListsPage } from '../features/inventory/PriceListsPage';
import { GoodsReceiptPage } from '../features/inventory/GoodsReceiptPage';
import { StockCardsPage } from '../features/inventory/StockCardsPage';
import { StockCountPage } from '../features/inventory/StockCountPage';
import { StockLedgerPage } from '../features/inventory/StockLedgerPage';
import { TransferStockPage } from '../features/inventory/TransferStockPage';
import { WarehousesPage } from '../features/inventory/WarehousesPage';
import { WasteEntryPage } from '../features/inventory/WasteEntryPage';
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
import { B2BLoginPage } from '../features/b2b/pages/B2BLoginPage';
import { B2BPortalPage } from '../features/b2b/pages/B2BPortalPage';
import { CustomerReportPage, InventoryReportPage, StockExtractPage } from '../features/reports/ReportPages';
import { StaffUsersPage } from '../features/staff/StaffUsersPage';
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

      {/* Active ERP core under /panel (future-sprint modules hidden until their sprint) */}
      <Route path={panelPath()} element={guard(<DashboardPage />)} />
      <Route path={panelPath('/firma')} element={guard(<CompanyProfilePage />)} />
      <Route path={panelPath('/ayarlar/kullanicilar')} element={guard(<StaffUsersPage />)} />
      <Route path={panelPath('/stok/kategoriler')} element={guard(<CategoriesPage />)} />
      <Route path={panelPath('/stok/kartlar')} element={guard(<StockCardsPage />)} />
      <Route path={panelPath('/stok/satinalma-fiyat-listesi')} element={guard(<PriceListsPage kind="Purchase" />)} />
      <Route path={panelPath('/stok/satis-fiyat-listesi')} element={guard(<PriceListsPage kind="Sales" />)} />
      <Route path={panelPath('/stok/defter')} element={guard(<StockLedgerPage />)} />
      <Route path={panelPath('/stok/depolar')} element={guard(<WarehousesPage />)} />
      <Route path={panelPath('/stok/devir-giris')} element={guard(<GoodsReceiptPage initialType="OpeningEntry" />)} />
      <Route path={panelPath('/stok/mal-kabul')} element={guard(<GoodsReceiptPage initialType="ManualEntry" />)} />
      <Route path={panelPath('/stok/manuel-cikis')} element={guard(<GoodsReceiptPage initialType="ManualOut" />)} />
      <Route path={panelPath('/stok/transfer')} element={guard(<TransferStockPage />)} />
      <Route path={panelPath('/stok/fire')} element={guard(<WasteEntryPage />)} />
      <Route path={panelPath('/stok/sayim')} element={guard(<StockCountPage />)} />
      <Route path={panelPath('/finans/musteriler')} element={guard(<PartyCardsPage title="Müşteriler" resource="Customers" />)} />
      <Route path={panelPath('/finans/tedarikciler')} element={guard(<PartyCardsPage title="Tedarikçiler" resource="Suppliers" />)} />
      <Route path={panelPath('/finans/cari-hareketler')} element={guard(<PartyTransactionsPage />)} />
      <Route path={panelPath('/raporlar/ekstre')} element={guard(<StockExtractPage />)} />
      <Route path={panelPath('/raporlar/envanter')} element={guard(<InventoryReportPage />)} />
      <Route path={panelPath('/raporlar/cari')} element={guard(<CustomerReportPage />)} />
      <Route path={panelPath('/login')} element={<LoginPage />} />
      <Route path={panelPath('/register')} element={<RegisterPage />} />

      {/* Panel-internal aliases & fallback */}
      <Route path={panelPath('/stok/manuel-giris')} element={<Navigate to={panelPath('/stok/mal-kabul')} replace />} />
      <Route path={panelPath('/stok/diger-giris')} element={<Navigate to={panelPath('/stok/mal-kabul')} replace />} />
      <Route path={panelPath('/stok/sarf-cikis')} element={<Navigate to={panelPath('/stok/manuel-cikis')} replace />} />
      <Route path={panelPath('/stok/diger-cikis')} element={<Navigate to={panelPath('/stok/manuel-cikis')} replace />} />
      <Route path={panelPath('/*')} element={<Navigate to={panelPath()} replace />} />

      {/* B2B stays at /bayi */}
      <Route path="/bayi/giris" element={<B2BLoginPage />} />
      <Route path="/bayi" element={<B2BPortalPage />} />

      {/* Legacy redirects */}
      <Route path="/magaza" element={<MagazaLegacyRedirect />} />
      <Route path="/magaza/*" element={<MagazaLegacyRedirect />} />
      <Route path="/login" element={<Navigate to={panelPath('/login')} replace />} />
      <Route path="/register" element={<Navigate to={panelPath('/register')} replace />} />
      <Route path="/firma" element={<LegacyPanelRedirect />} />
      <Route path="/firma/*" element={<LegacyPanelRedirect />} />
      <Route path="/stok/*" element={<LegacyPanelRedirect />} />
      <Route path="/finans/*" element={<LegacyPanelRedirect />} />
      <Route path="/raporlar/*" element={<LegacyPanelRedirect />} />
      <Route path="/ayarlar/*" element={<LegacyPanelRedirect />} />
    </Routes>
  );
}
