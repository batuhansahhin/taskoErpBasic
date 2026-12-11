import { ErpTabbedPage } from '../../shared/components/coreui';
import { B2COrdersPage } from '../b2c-admin/B2CAdminPages';
import { OrdersPoolPage } from './pages/OrdersPoolPage';

/**
 * Gelen Siparişler: tüm kanalların sipariş havuzu. Vitrin sekmesi havale onayı, iade talebi ve takip
 * mesajı gibi yalnız vitrin siparişine özgü işlemleri taşır; yalnız vitrin yetkilisine görünür.
 */
export function IncomingOrdersPage() {
  return (
    <ErpTabbedPage
      label="Sipariş sekmeleri"
      tabs={[
        { id: 'tum', title: 'Tüm Kanallar', roles: ['Administrator', 'StockClerk', 'B2CManager'], content: <OrdersPoolPage /> },
        { id: 'vitrin', title: 'Vitrin (B2C)', roles: ['Administrator', 'B2CManager'], content: <B2COrdersPage /> },
      ]}
    />
  );
}
