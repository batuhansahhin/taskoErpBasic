import { type FormEvent, useEffect, useState } from 'react';
import { CBadge, CButton, CFormCheck, CFormInput, CFormLabel, CFormSelect } from '@coreui/react';
import { BadgeCheck, MessageCircle, PackageCheck, Plus, Power, RotateCcw, ShoppingCart, TicketPercent, Truck, Undo2 } from 'lucide-react';
import { useNavigate } from 'react-router-dom';
import { panelPath } from '../../app/surfaces';
import { useAuth } from '../../components/api-authorization/AuthContext';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import { errorText } from '../../shared/api/httpClient';
import {
  ErpFormShell,
  ErpListView,
  ErpQuickModal,
  ErpStatusBadge,
  type ErpActiveFilterChip,
  type ErpListColumn,
} from '../../shared/components/coreui';
import { oneOf, usePreference } from '../../shared/storage/preferences';
import { setMarketplaceOrderStatus } from '../marketplaces/api/marketplaceApi';
import {
  confirmB2CTransfer,
  createB2CCoupon,
  listB2CCoupons,
  listB2COrders,
  listCarriers,
  resolveB2CReturnRequest,
  setB2CCouponActive,
  setB2COrderCarrier,
  type B2CCoupon,
  type B2COrder,
  type Carrier,
} from './api/b2cAdminApi';

function money(value: number) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

const statusLabels: Record<string, string> = {
  New: 'Yeni',
  Packed: 'Paketlendi',
  Shipped: 'Kargolandı',
  Cancelled: 'İptal',
};

const statusTones: Record<string, 'info' | 'warning' | 'success' | 'secondary'> = {
  New: 'info',
  Packed: 'warning',
  Shipped: 'success',
  Cancelled: 'secondary',
};

function whatsAppLink(order: B2COrder, cargoCode: string, statusOverride?: string) {
  const digits = (order.phone || '').replace(/\D/g, '').replace(/^0+/, '');
  if (!digits) return null;
  const phone = digits.startsWith('90') ? digits : `90${digits}`;
  const status = statusOverride ?? statusLabels[order.status] ?? order.status;
  const cargo = cargoCode
    ? ` Kargo takip numaranız: ${cargoCode}. Paketinizi bu kod ile takip edebilirsiniz.`
    : ' Kargo takip bilgisi henüz oluşmadı.';
  const text = `Merhaba ${order.customerName}, ${order.orderNumber} numaralı siparişinizin durumu: ${status}.${cargo}`;
  return `https://wa.me/${phone}?text=${encodeURIComponent(text)}`;
}

function openWhatsAppTracking(order: B2COrder, cargoCode: string) {
  const href = whatsAppLink(order, cargoCode, 'Kargolandı');
  if (!href || !cargoCode.trim()) return false;
  window.open(href, '_blank', 'noopener,noreferrer');
  return true;
}

function paymentStatusLabel(value?: string | number | null) {
  if (value === 'Paid' || value === 2) return 'Ödendi';
  if (value === 'Pending' || value === 1) return 'Bekliyor';
  if (value === 'Failed' || value === 3) return 'Başarısız';
  return '—';
}

function paymentText(order: B2COrder) {
  if (order.paymentMethod === 'Havale-EFT') return order.transferReceived ? 'Havale onaylandı' : 'Havale bekliyor';
  if (order.paymentMethod === 'Kredi Kartı') return `Kart · ${paymentStatusLabel(order.paymentStatus)}`;
  return order.paymentMethod || '—';
}

function transferReady(order: B2COrder) {
  if (order.paymentMethod === 'Havale-EFT') return order.transferReceived;
  if (order.paymentMethod === 'Kredi Kartı') return order.paymentStatus === 'Paid' || order.paymentStatus === 2;
  return true;
}

function invoiceText(order: B2COrder) {
  return order.invoiceType === 'Kurumsal'
    ? [order.companyTitle, order.taxId && `VKN ${order.taxId}`].filter(Boolean).join(' · ')
    : (order.invoiceType || 'Bireysel');
}

type OrderFilter = 'all' | 'New' | 'Packed' | 'Shipped' | 'transfer' | 'return';
const isOrderFilter = oneOf<OrderFilter>('all', 'New', 'Packed', 'Shipped', 'transfer', 'return');
const orderFilterLabels: Record<OrderFilter, string> = {
  all: 'Tümü',
  New: 'Yeni',
  Packed: 'Paketlendi',
  Shipped: 'Kargolandı',
  transfer: 'Havale bekleyen',
  return: 'İade talebi olan',
};

function orderMatches(order: B2COrder, filter: OrderFilter, term: string) {
  if (filter === 'transfer' && !(order.paymentMethod === 'Havale-EFT' && !order.transferReceived)) return false;
  if (filter === 'return' && !order.returnRequested) return false;
  if ((filter === 'New' || filter === 'Packed' || filter === 'Shipped') && order.status !== filter) return false;
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [order.orderNumber, order.documentNo, order.customerName, order.cargoTrackingCode ?? '']
    .some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

export function B2COrdersPage() {
  const navigate = useNavigate();
  const { canAccess } = useAuth();
  // İade fişi stok yetkisi ister (İade İşlemleri); vitrin yöneticisi talebi yalnız kapatır.
  const canTakeReturn = canAccess(['Administrator', 'StockClerk']);
  const [filter, setFilter, resetFilter] = usePreference<OrderFilter>('filters.b2cOrders.state', 'all', isOrderFilter);
  const [orders, setOrders] = useState<B2COrder[]>([]);
  const [search, setSearch] = useState('');
  const [shipping, setShipping] = useState<B2COrder | null>(null);
  const [cargoCode, setCargoCode] = useState('');
  const [carrierId, setCarrierId] = useState('');
  const [carriers, setCarriers] = useState<Carrier[]>([]);
  const [notify, setNotify] = useState(true);
  const [error, setError] = useState('');
  const [modalError, setModalError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const load = () => listB2COrders().then(setOrders).catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
    listCarriers().then(setCarriers).catch(reason => setError(errorText(reason)));
  }, []);

  const run = async (action: () => Promise<unknown>, text: string) => {
    setError('');
    setMessage('');
    try {
      await action();
      setMessage(text);
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const openShip = (order: B2COrder) => {
    setCargoCode(order.cargoTrackingCode ?? '');
    setCarrierId(order.carrierId ? String(order.carrierId) : '');
    setNotify(Boolean(order.phone));
    setModalError('');
    setShipping(order);
  };

  const ship = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!shipping) return;
    const code = cargoCode.trim();
    setSaving(true);
    setModalError('');
    setMessage('');
    try {
      if (shipping.deliveryMethod !== 'StorePickup' && carrierId && Number(carrierId) !== shipping.carrierId) {
        await setB2COrderCarrier(shipping.id, Number(carrierId));
      }
      await setMarketplaceOrderStatus(shipping.id, { status: 'Shipped', cargoTrackingCode: code });
      if (notify && code && transferReady(shipping)) openWhatsAppTracking(shipping, code);
      setMessage(`${shipping.orderNumber} kargolandı.`);
      setShipping(null);
      await load();
    } catch (reason) {
      setModalError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const notifyTracking = (order: B2COrder) => {
    const code = (order.cargoTrackingCode ?? '').trim();
    if (!transferReady(order)) {
      setError('Önce havaleyi onaylayın.');
      return;
    }
    if (!code) {
      setError('WhatsApp için önce kargo takip kodu girin (Kargolandı).');
      return;
    }
    setError('');
    openWhatsAppTracking(order, code);
  };

  const columns: ErpListColumn<B2COrder>[] = [
    { key: 'orderNumber', label: 'Sipariş', locked: true, render: row => <span className="tasko-code-link">{row.orderNumber}</span> },
    { key: 'document', label: 'Fiş', defaultHidden: true, render: row => row.documentNo },
    { key: 'date', label: 'Tarih', render: row => new Date(row.orderDate).toLocaleDateString('tr-TR') },
    { key: 'customer', label: 'Müşteri', render: row => row.customerName },
    { key: 'invoice', label: 'Fatura', defaultHidden: true, render: row => invoiceText(row) || '—' },
    {
      key: 'payment',
      label: 'Ödeme',
      render: row => (row.paymentMethod === 'Havale-EFT' && !row.transferReceived
        ? <ErpStatusBadge tone="warning" label="Havale bekliyor" />
        : paymentText(row)),
    },
    {
      key: 'gift',
      label: 'Hediye',
      render: row => ((row.wantGiftPackage || row.giftNote)
        ? <CBadge color="info" className="fw-normal" title={row.giftNote || undefined}>{row.wantGiftPackage ? 'Hediye paketi' : 'Not'}</CBadge>
        : '—'),
    },
    {
      key: 'return',
      label: 'İade',
      render: row => (row.returnRequested
        ? <CBadge color="danger" className="fw-normal" title={row.returnRequestNote || undefined}>İade talebi</CBadge>
        : '—'),
    },
    {
      key: 'status',
      label: 'Durum',
      render: row => <ErpStatusBadge tone={statusTones[row.status] ?? 'secondary'} label={statusLabels[row.status] ?? row.status} />,
    },
    {
      key: 'delivery',
      label: 'Teslimat',
      render: row => (row.deliveryMethod === 'StorePickup' ? 'Mağazadan teslim' : row.carrierName || 'Kargo (taşıyıcı yok)'),
    },
    {
      key: 'cargo',
      label: 'Kargo Kodu',
      render: row => (row.trackingUrl
        ? <a href={row.trackingUrl} target="_blank" rel="noreferrer">{row.cargoTrackingCode}</a>
        : row.cargoTrackingCode || '—'),
    },
    { key: 'total', label: 'Tutar', align: 'end', render: row => `${money(row.total)} TL` },
  ];

  const activeFilters: ErpActiveFilterChip[] = filter === 'all'
    ? []
    : [{ key: 'state', label: `Durum: ${orderFilterLabels[filter]}`, onRemove: resetFilter }];

  return (
    <>
      <ErpListView
        storageKey="b2cOrders"
        tableId="b2c-orders"
        searchId="b2c-order-search"
        icon={<ShoppingCart size={20} strokeWidth={2.1} />}
        title="B2C Siparişleri"
        subtitle="Vitrin siparişleri, havale onayı, kargo ve iade talepleri"
        error={error}
        message={message}
        searchValue={search}
        searchPlaceholder="Sipariş no, fiş, müşteri veya kargo kodu ara..."
        onSearchChange={setSearch}
        drawerFilters={(
          <div>
            <CFormLabel htmlFor="b2c-order-filter">Durum</CFormLabel>
            <CFormSelect id="b2c-order-filter" size="sm" value={filter} onChange={event => setFilter(event.target.value as OrderFilter)}>
              {(Object.keys(orderFilterLabels) as OrderFilter[]).map(key => <option key={key} value={key}>{orderFilterLabels[key]}</option>)}
            </CFormSelect>
          </div>
        )}
        activeFilters={activeFilters}
        onResetFilters={resetFilter}
        columns={columns}
        rows={orders.filter(order => orderMatches(order, filter, search.trim()))}
        rowKey={row => row.id}
        emptyText="B2C siparişi yok."
        rowActions={order => [
          ...(order.paymentMethod === 'Havale-EFT' && !order.transferReceived
            ? [{
                key: 'transfer',
                label: 'Havaleyi Onayla',
                icon: <BadgeCheck size={14} aria-hidden="true" />,
                onClick: () => run(() => confirmB2CTransfer(order.id), `${order.orderNumber} havalesi onaylandı.`),
              }]
            : []),
          ...(order.status === 'New'
            ? [{
                key: 'packed',
                label: 'Paketlendi',
                icon: <PackageCheck size={14} aria-hidden="true" />,
                onClick: () => run(
                  () => setMarketplaceOrderStatus(order.id, { status: 'Packed', cargoTrackingCode: order.cargoTrackingCode ?? '' }),
                  `${order.orderNumber} paketlendi.`,
                ),
              }]
            : []),
          ...(order.status !== 'Shipped' && order.status !== 'Cancelled'
            ? [{ key: 'shipped', label: order.deliveryMethod === 'StorePickup' ? 'Teslim Edildi…' : 'Kargolandı…', icon: <Truck size={14} aria-hidden="true" />, onClick: () => openShip(order) }]
            : []),
          ...(order.phone
            ? [{ key: 'whatsapp', label: 'WhatsApp Takip Gönder', icon: <MessageCircle size={14} aria-hidden="true" />, onClick: () => notifyTracking(order) }]
            : []),
          ...(order.returnRequested && canTakeReturn && order.status !== 'New'
            ? [{
                key: 'take-return',
                label: 'İadeyi Al',
                icon: <RotateCcw size={14} aria-hidden="true" />,
                onClick: () => navigate(`${panelPath('/stok/iade')}?satis=${encodeURIComponent(order.documentNo)}`),
              }]
            : []),
          ...(order.returnRequested
            ? [{
                key: 'return',
                label: 'İade Talebini Kapat',
                icon: <Undo2 size={14} aria-hidden="true" />,
                onClick: () => run(() => resolveB2CReturnRequest(order.id), `${order.orderNumber} iade talebi kapatıldı.`),
              }]
            : []),
        ]}
      />

      <ErpQuickModal
        visible={shipping !== null}
        title="Kargoya Ver"
        subtitle={shipping ? `${shipping.orderNumber} · ${shipping.customerName}` : undefined}
        onClose={() => setShipping(null)}
        footer={(
          <>
            <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setShipping(null)}>Vazgeç</CButton>
            <CButton type="submit" form="b2c-ship-form" size="sm" color="primary" disabled={saving}>Kargolandı</CButton>
          </>
        )}
      >
        <form id="b2c-ship-form" className="d-flex flex-column gap-3 tasko-calm-form" onSubmit={ship}>
          {modalError && <div className="alert alert-danger mb-0 py-2 small" role="alert">{modalError}</div>}
          {shipping?.deliveryMethod === 'StorePickup' ? (
            <small className="text-body-secondary">Mağazadan teslim siparişi: taşıyıcı ve kargo ücreti yoktur.</small>
          ) : (
            <div>
              <CFormLabel htmlFor="b2c-ship-carrier">Taşıyıcı</CFormLabel>
              <CFormSelect id="b2c-ship-carrier" size="sm" value={carrierId} onChange={event => setCarrierId(event.target.value)}>
                <option value="">Seçilmedi</option>
                {carriers.filter(carrier => carrier.isActive || carrier.id === shipping?.carrierId).map(carrier => (
                  <option key={carrier.id} value={carrier.id}>{carrier.name}</option>
                ))}
              </CFormSelect>
            </div>
          )}
          <div>
            <CFormLabel htmlFor="b2c-ship-cargo">Kargo takip kodu</CFormLabel>
            <CFormInput id="b2c-ship-cargo" size="sm" value={cargoCode} onChange={event => setCargoCode(event.target.value)} />
          </div>
          {shipping?.phone && (
            <CFormCheck
              id="b2c-ship-notify"
              label="Müşteriye WhatsApp ile takip kodunu gönder"
              checked={notify}
              disabled={!transferReady(shipping)}
              onChange={event => setNotify(event.target.checked)}
            />
          )}
          {shipping && !transferReady(shipping) && <small className="text-body-secondary">Ödeme onaylanmadan WhatsApp bildirimi gönderilmez.</small>}
        </form>
      </ErpQuickModal>
    </>
  );
}

type CouponForm = {
  code: string;
  discountType: 'Percentage' | 'FixedAmount';
  discountValue: number;
  minCartTotal: number;
  usageLimit: number;
  expiresAt: string;
  isActive: boolean;
};

const emptyCoupon: CouponForm = {
  code: '',
  discountType: 'Percentage',
  discountValue: 10,
  minCartTotal: 0,
  usageLimit: 0,
  expiresAt: '',
  isActive: true,
};

type CouponFilter = 'all' | 'active' | 'passive';
const isCouponFilter = oneOf<CouponFilter>('all', 'active', 'passive');

export function B2CCouponsPage() {
  const { formDisplayMode } = useUiPreferences();
  const [filter, setFilter, resetFilter] = usePreference<CouponFilter>('filters.b2cCoupons.status', 'all', isCouponFilter);
  const [rows, setRows] = useState<B2CCoupon[]>([]);
  const [search, setSearch] = useState('');
  const [creating, setCreating] = useState(false);
  const [form, setForm] = useState<CouponForm>(emptyCoupon);
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const load = () => listB2CCoupons().then(setRows).catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
  }, []);

  const patch = (next: Partial<CouponForm>) => setForm(current => ({ ...current, ...next }));

  const create = async (event: FormEvent) => {
    event.preventDefault();
    setSaving(true);
    setFormError('');
    setMessage('');
    try {
      await createB2CCoupon({
        code: form.code,
        discountType: form.discountType,
        discountValue: Number(form.discountValue || 0),
        minCartTotal: Number(form.minCartTotal || 0),
        usageLimit: Number(form.usageLimit || 0),
        expiresAt: form.expiresAt ? new Date(form.expiresAt).toISOString() : null,
        isActive: form.isActive,
      });
      setMessage(`${form.code} kuponu oluşturuldu.`);
      setCreating(false);
      setForm(emptyCoupon);
      await load();
    } catch (reason) {
      setFormError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const toggle = async (row: B2CCoupon) => {
    setError('');
    setMessage('');
    try {
      await setB2CCouponActive(row.id, !row.isActive);
      setMessage(`${row.code} ${row.isActive ? 'pasife alındı' : 'aktifleştirildi'}.`);
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const needle = search.trim().toLocaleLowerCase('tr-TR');
  const visibleRows = rows
    .filter(row => filter === 'all' || (filter === 'active') === row.isActive)
    .filter(row => !needle || row.code.toLocaleLowerCase('tr-TR').includes(needle));

  const activeFilters: ErpActiveFilterChip[] = filter === 'all'
    ? []
    : [{ key: 'status', label: `Durum: ${filter === 'active' ? 'Aktif' : 'Pasif'}`, onRemove: resetFilter }];

  const columns: ErpListColumn<B2CCoupon>[] = [
    { key: 'code', label: 'Kod', locked: true, render: row => <span className="tasko-code-link font-monospace">{row.code}</span> },
    { key: 'discount', label: 'İndirim', render: row => (row.discountType === 'Percentage' ? `%${row.discountValue}` : `${money(row.discountValue)} TL`) },
    { key: 'min', label: 'Minimum Sepet', align: 'end', render: row => `${money(row.minCartTotal)} TL` },
    { key: 'usage', label: 'Kullanım', align: 'end', render: row => `${row.usedCount}${row.usageLimit > 0 ? ` / ${row.usageLimit}` : ''}` },
    { key: 'expires', label: 'Son Kullanma', render: row => (row.expiresAt ? new Date(row.expiresAt).toLocaleString('tr-TR') : '—') },
    {
      key: 'status',
      label: 'Durum',
      render: row => (row.isActive ? <ErpStatusBadge tone="success" label="Aktif" /> : <ErpStatusBadge tone="secondary" label="Pasif" />),
    },
  ];

  const showList = !creating || formDisplayMode === 'drawer';

  return (
    <>
      {showList && (
        <ErpListView
          storageKey="b2cCoupons"
          tableId="b2c-coupons"
          searchId="b2c-coupon-search"
          icon={<TicketPercent size={20} strokeWidth={2.1} />}
          title="Kuponlar"
          subtitle="Vitrin indirim kuponları, kullanım limiti ve son kullanma tarihi"
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Kupon kodu ara..."
          onSearchChange={setSearch}
          drawerFilters={(
            <div>
              <CFormLabel htmlFor="b2c-coupon-filter">Durum</CFormLabel>
              <CFormSelect id="b2c-coupon-filter" size="sm" value={filter} onChange={event => setFilter(event.target.value as CouponFilter)}>
                <option value="all">Tümü</option>
                <option value="active">Aktif</option>
                <option value="passive">Pasif</option>
              </CFormSelect>
            </div>
          )}
          activeFilters={activeFilters}
          onResetFilters={resetFilter}
          headerActions={(
            <CButton id="coupon-new" type="button" size="sm" color="primary" onClick={() => { setForm(emptyCoupon); setFormError(''); setCreating(true); }}>
              <Plus size={14} aria-hidden="true" />
              <span>Yeni Kupon</span>
            </CButton>
          )}
          columns={columns}
          rows={visibleRows}
          rowKey={row => row.id}
          emptyText="Kupon yok."
          rowActions={row => [
            { key: 'toggle', label: row.isActive ? 'Pasife Al' : 'Aktifleştir', icon: <Power size={14} aria-hidden="true" />, onClick: () => toggle(row) },
          ]}
        />
      )}

      <ErpFormShell
        visible={creating}
        icon={<TicketPercent size={18} aria-hidden="true" />}
        breadcrumb={['B2C Vitrin', 'Kuponlar']}
        title="Yeni Kupon"
        subtitle="Vitrinde sepette kullanılacak indirim kuponu"
        formId="b2c-coupon"
        saveButtonId="coupon-save"
        saveLabel="Kupon Oluştur"
        onClose={() => setCreating(false)}
        onSubmit={create}
        error={formError}
        saving={saving}
        generalTab={(
          <div className="d-flex flex-column gap-3">
            <div>
              <CFormLabel htmlFor="coupon-code">Kupon kodu</CFormLabel>
              <CFormInput id="coupon-code" size="sm" required maxLength={40} value={form.code} onChange={event => patch({ code: event.target.value })} />
            </div>
            <div className="row g-3">
              <div className="col-sm-6">
                <CFormLabel htmlFor="coupon-type">İndirim tipi</CFormLabel>
                <CFormSelect id="coupon-type" size="sm" value={form.discountType} onChange={event => patch({ discountType: event.target.value === 'FixedAmount' ? 'FixedAmount' : 'Percentage' })}>
                  <option value="Percentage">Yüzde</option>
                  <option value="FixedAmount">Sabit tutar</option>
                </CFormSelect>
              </div>
              <div className="col-sm-6">
                <CFormLabel htmlFor="coupon-value">İndirim değeri</CFormLabel>
                <CFormInput id="coupon-value" size="sm" type="number" min="0.01" step="0.01" value={form.discountValue} onChange={event => patch({ discountValue: Number(event.target.value || 0) })} />
              </div>
            </div>
            <CFormCheck id="coupon-active" label="Aktif" checked={form.isActive} onChange={event => patch({ isActive: event.target.checked })} />
          </div>
        )}
        detailTab={(
          <div className="d-flex flex-column gap-3">
            <div>
              <CFormLabel htmlFor="coupon-min">Minimum sepet tutarı (TL)</CFormLabel>
              <CFormInput id="coupon-min" size="sm" type="number" min="0" step="0.01" value={form.minCartTotal} onChange={event => patch({ minCartTotal: Number(event.target.value || 0) })} />
            </div>
            <div>
              <CFormLabel htmlFor="coupon-limit">Kullanım limiti (0 = sınırsız)</CFormLabel>
              <CFormInput id="coupon-limit" size="sm" type="number" min="0" step="1" value={form.usageLimit} onChange={event => patch({ usageLimit: Number(event.target.value || 0) })} />
            </div>
            <div>
              <CFormLabel htmlFor="coupon-expires">Son kullanma</CFormLabel>
              <CFormInput id="coupon-expires" size="sm" type="datetime-local" value={form.expiresAt} onChange={event => patch({ expiresAt: event.target.value })} />
            </div>
          </div>
        )}
      />
    </>
  );
}
