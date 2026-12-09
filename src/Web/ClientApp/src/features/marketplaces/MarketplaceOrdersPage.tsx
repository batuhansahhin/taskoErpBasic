import { type FormEvent, useEffect, useState } from 'react';
import { CButton, CFormCheck, CFormInput, CFormLabel, CFormSelect } from '@coreui/react';
import { Barcode, CheckSquare, Download, FlaskConical, PackageCheck, Plus, Printer, ShoppingBag, Square, Truck, Upload } from 'lucide-react';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import { errorText } from '../../shared/api/httpClient';
import type { MarketplaceOrderStatus, SalesChannel } from '../../shared/api/enums';
import {
  ErpFormShell,
  ErpListView,
  ErpQuickModal,
  ErpStatusBadge,
  type ErpActiveFilterChip,
  type ErpListColumn,
} from '../../shared/components/coreui';
import { isString, oneOf, usePreference } from '../../shared/storage/preferences';
import {
  type MarketplaceOrderListItem,
  createMarketplaceOrder,
  downloadOrderExcel,
  listMarketplaceOrders,
  setMarketplaceOrderStatus,
} from './api/marketplaceApi';
import { ExcelImportModal } from './pages/ExcelImportModal';
import { ManualOrderModal } from './pages/ManualOrderModal';

type StatusFilter = '' | 'New' | 'Packed' | 'Shipped';
const isStatusFilter = oneOf<StatusFilter>('', 'New', 'Packed', 'Shipped');

const statuses: [StatusFilter, string][] = [
  ['', 'Tümü'],
  ['New', 'Yeni'],
  ['Packed', 'Paketlendi'],
  ['Shipped', 'Kargolandı'],
];

const channelLabels: Partial<Record<SalesChannel, string>> = {
  Trendyol: 'Trendyol',
  Hepsiburada: 'Hepsiburada',
  Ciceksepeti: 'Çiçeksepeti',
  B2C: 'B2C',
};

const statusBadge: Partial<Record<MarketplaceOrderStatus, { tone: 'info' | 'warning' | 'success' | 'secondary'; label: string }>> = {
  New: { tone: 'info', label: 'Yeni' },
  Packed: { tone: 'warning', label: 'Paketlendi' },
  Shipped: { tone: 'success', label: 'Kargolandı' },
};

function money(value: number) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

function place(order: MarketplaceOrderListItem) {
  return [order.city, order.district].filter(Boolean).join(' / ');
}

function matches(row: MarketplaceOrderListItem, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.orderNumber, row.customerName, row.documentNo, row.cargoTrackingCode ?? '']
    .some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

type SimulateDraft = {
  channel: string;
  externalBarcode: string;
  quantity: string;
  customerName: string;
  city: string;
  district: string;
  cargoTrackingCode: string;
};

const emptySimulate: SimulateDraft = {
  channel: 'Trendyol',
  externalBarcode: '',
  quantity: '1',
  customerName: '',
  city: '',
  district: '',
  cargoTrackingCode: '',
};

export function MarketplaceOrdersPage() {
  const { formDisplayMode } = useUiPreferences();
  const [status, setStatus] = usePreference<StatusFilter>('filters.marketplaceOrders.status', 'New', isStatusFilter);
  const [channel, setChannel, resetChannel] = usePreference('filters.marketplaceOrders.channel', '', isString);
  const [orders, setOrders] = useState<MarketplaceOrderListItem[]>([]);
  const [selected, setSelected] = useState<number[]>([]);
  const [search, setSearch] = useState('');
  const [preview, setPreview] = useState<MarketplaceOrderListItem[] | null>(null);
  const [simulateOpen, setSimulateOpen] = useState(false);
  const [manualOpen, setManualOpen] = useState(false);
  const [excelOpen, setExcelOpen] = useState(false);
  const [draft, setDraft] = useState<SimulateDraft>(emptySimulate);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [saving, setSaving] = useState(false);

  const load = (nextStatus: StatusFilter = status) => {
    const params = new URLSearchParams();
    if (nextStatus) params.set('status', nextStatus);
    listMarketplaceOrders(params.toString())
      .then(rows => {
        setOrders(rows ?? []);
        setSelected([]);
      })
      .catch(reason => setError(errorText(reason)));
  };

  useEffect(() => {
    load(status);
  }, [status]);

  const reloadNew = () => {
    if (status === 'New') load('New');
    else setStatus('New');
  };

  const toggle = (id: number) => {
    setSelected(current => current.includes(id) ? current.filter(item => item !== id) : [...current, id]);
  };

  const patch = (next: Partial<SimulateDraft>) => setDraft(current => ({ ...current, ...next }));

  const simulate = async (event: FormEvent) => {
    event.preventDefault();
    setSaving(true);
    setFormError('');
    setMessage('');
    try {
      const created = await createMarketplaceOrder({
        channel: draft.channel,
        customerName: draft.customerName,
        city: draft.city,
        district: draft.district,
        cargoTrackingCode: draft.cargoTrackingCode,
        lines: [{ externalBarcode: draft.externalBarcode, quantity: Number(draft.quantity) }],
      });
      setMessage(`${created.orderNumber} havuza alındı. Belge ${created.documentNo}.`);
      setSimulateOpen(false);
      setDraft(emptySimulate);
      reloadNew();
    } catch (reason) {
      setFormError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const mark = async (order: MarketplaceOrderListItem, next: MarketplaceOrderStatus) => {
    setError('');
    setMessage('');
    try {
      await setMarketplaceOrderStatus(order.id, { status: next, cargoTrackingCode: order.cargoTrackingCode });
      setMessage(`${order.orderNumber} ${next === 'Packed' ? 'paketlendi' : 'kargolandı'}.`);
      load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const exportExcel = () => {
    downloadOrderExcel(`/api/orders/export-excel${status ? `?status=${status}` : ''}`, 'siparisler.xlsx')
      .catch(reason => setError(errorText(reason)));
  };

  const visibleRows = orders
    .filter(order => !channel || order.channel === channel)
    .filter(order => matches(order, search.trim()));
  const allSelected = visibleRows.length > 0 && visibleRows.every(row => selected.includes(row.id));
  const showList = !(simulateOpen || manualOpen) || formDisplayMode === 'drawer';

  const resetAll = () => {
    setStatus('');
    resetChannel();
  };

  const activeFilters: ErpActiveFilterChip[] = [
    ...(status ? [{ key: 'status', label: `Durum: ${statuses.find(([value]) => value === status)?.[1] ?? status}`, onRemove: () => setStatus('') }] : []),
    ...(channel ? [{ key: 'channel', label: `Kanal: ${channelLabels[channel as SalesChannel] ?? channel}`, onRemove: resetChannel }] : []),
  ];

  const columns: ErpListColumn<MarketplaceOrderListItem>[] = [
    {
      key: 'select',
      label: 'Seç',
      locked: true,
      render: row => (
        <span onClick={event => event.stopPropagation()}>
          <CFormCheck aria-label={`${row.orderNumber} seç`} checked={selected.includes(row.id)} onChange={() => toggle(row.id)} />
        </span>
      ),
    },
    { key: 'orderNumber', label: 'Sipariş', locked: true, render: row => <span className="tasko-code-link">{row.orderNumber}</span> },
    { key: 'date', label: 'Tarih', defaultHidden: true, render: row => new Date(row.orderDate).toLocaleDateString('tr-TR') },
    { key: 'channel', label: 'Kanal', render: row => channelLabels[row.channel] ?? row.channel },
    { key: 'customer', label: 'Müşteri', render: row => row.customerName },
    { key: 'place', label: 'İl / İlçe', render: row => place(row) || '—' },
    { key: 'cargo', label: 'Kargo', render: row => row.cargoTrackingCode || '—' },
    { key: 'total', label: 'Tutar', align: 'end', render: row => `${money(row.total)} TL` },
    { key: 'document', label: 'Belge', render: row => row.documentNo },
    {
      key: 'status',
      label: 'Durum',
      render: row => {
        const badge = statusBadge[row.status];
        return badge ? <ErpStatusBadge tone={badge.tone} label={badge.label} /> : row.status;
      },
    },
  ];

  return (
    <>
      {showList && (
        <ErpListView
          storageKey="marketplaceOrders"
          tableId="order-list"
          searchId="order-search"
          icon={<ShoppingBag size={20} strokeWidth={2.1} />}
          title="Gelen Siparişler"
          subtitle="Pazaryeri, manuel ve Excel siparişleri; paketleme ve kargo durumu"
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Sipariş no, müşteri, belge veya kargo kodu ara..."
          onSearchChange={setSearch}
          drawerFilters={(
            <>
              <div>
                <CFormLabel htmlFor="order-status">Durum</CFormLabel>
                <CFormSelect id="order-status" size="sm" value={status} onChange={event => setStatus(event.target.value as StatusFilter)}>
                  {statuses.map(([value, label]) => <option key={value || 'all'} value={value}>{label}</option>)}
                </CFormSelect>
              </div>
              <div>
                <CFormLabel htmlFor="order-channel">Kanal</CFormLabel>
                <CFormSelect id="order-channel" size="sm" value={channel} onChange={event => setChannel(event.target.value)}>
                  <option value="">Tümü</option>
                  {Object.entries(channelLabels).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
                </CFormSelect>
              </div>
            </>
          )}
          activeFilters={activeFilters}
          onResetFilters={resetAll}
          headerActions={(
            <>
              <CButton id="excel-export" type="button" size="sm" color="light" className="tasko-btn-outline" onClick={exportExcel}>
                <Download size={14} aria-hidden="true" />
                <span>Dışa Aktar</span>
              </CButton>
              <CButton id="excel-import-open" type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setExcelOpen(true)}>
                <Upload size={14} aria-hidden="true" />
                <span>Excel'den Yükle</span>
              </CButton>
              <CButton id="manual-order-open" type="button" size="sm" color="primary" onClick={() => setManualOpen(true)}>
                <Plus size={14} aria-hidden="true" />
                <span>Yeni Sipariş</span>
              </CButton>
            </>
          )}
          toolbar={(
            <>
              <CButton type="button" size="sm" color="light" className="tasko-btn-outline" disabled={visibleRows.length === 0}
                onClick={() => setSelected(allSelected ? [] : visibleRows.map(row => row.id))}>
                {allSelected ? <Square size={14} aria-hidden="true" /> : <CheckSquare size={14} aria-hidden="true" />}
                <span>{allSelected ? 'Seçimi Kaldır' : 'Tümünü Seç'}</span>
              </CButton>
              <CButton id="order-preview" type="button" size="sm" color="light" className="tasko-btn-outline" disabled={selected.length === 0}
                onClick={() => setPreview(orders.filter(order => selected.includes(order.id)))}>
                <Barcode size={14} aria-hidden="true" />
                <span>Kargo Barkodu ({selected.length})</span>
              </CButton>
              <CButton id="order-simulate" type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => { setFormError(''); setSimulateOpen(true); }}>
                <FlaskConical size={14} aria-hidden="true" />
                <span>Test Siparişi</span>
              </CButton>
            </>
          )}
          columns={columns}
          rows={visibleRows}
          rowKey={row => row.id}
          emptyText="Sipariş yok."
          rowActions={row => [
            ...(row.status === 'New'
              ? [{ key: 'packed', label: 'Paketlendi', icon: <PackageCheck size={14} aria-hidden="true" />, onClick: () => mark(row, 'Packed') }]
              : []),
            ...(row.status === 'Packed'
              ? [{ key: 'shipped', label: 'Kargolandı', icon: <Truck size={14} aria-hidden="true" />, onClick: () => mark(row, 'Shipped') }]
              : []),
            { key: 'barcode', label: 'Kargo Barkodu', icon: <Barcode size={14} aria-hidden="true" />, onClick: () => setPreview([row]) },
          ]}
        />
      )}

      <ErpFormShell
        visible={simulateOpen}
        icon={<FlaskConical size={18} aria-hidden="true" />}
        breadcrumb={['Sipariş & Sevkiyat', 'Gelen Siparişler']}
        title="Test Siparişi"
        subtitle="Pazaryeri barkoduyla havuza deneme siparişi düşer."
        formId="simulate-form"
        saveButtonId="simulate-save"
        saveLabel="Havuza Al"
        onClose={() => setSimulateOpen(false)}
        onSubmit={simulate}
        error={formError}
        saving={saving}
        generalTab={(
          <div className="d-flex flex-column gap-3">
            <div>
              <CFormLabel htmlFor="simulate-channel">Kanal</CFormLabel>
              <CFormSelect id="simulate-channel" size="sm" value={draft.channel} onChange={event => patch({ channel: event.target.value })}>
                <option value="Trendyol">Trendyol</option>
                <option value="Hepsiburada">Hepsiburada</option>
                <option value="Ciceksepeti">Çiçeksepeti</option>
              </CFormSelect>
            </div>
            <div className="row g-3">
              <div className="col-sm-8">
                <CFormLabel htmlFor="simulate-barcode">Pazaryeri barkodu</CFormLabel>
                <CFormInput id="simulate-barcode" size="sm" required value={draft.externalBarcode} onChange={event => patch({ externalBarcode: event.target.value })} />
              </div>
              <div className="col-sm-4">
                <CFormLabel htmlFor="simulate-qty">Adet</CFormLabel>
                <CFormInput id="simulate-qty" size="sm" type="number" min="0.0001" step="any" required value={draft.quantity} onChange={event => patch({ quantity: event.target.value })} />
              </div>
            </div>
            <div>
              <CFormLabel htmlFor="simulate-customer">Müşteri</CFormLabel>
              <CFormInput id="simulate-customer" size="sm" required value={draft.customerName} onChange={event => patch({ customerName: event.target.value })} />
            </div>
          </div>
        )}
        detailTab={(
          <div className="d-flex flex-column gap-3">
            <div className="row g-3">
              <div className="col-sm-6">
                <CFormLabel htmlFor="simulate-city">İl</CFormLabel>
                <CFormInput id="simulate-city" size="sm" value={draft.city} onChange={event => patch({ city: event.target.value })} />
              </div>
              <div className="col-sm-6">
                <CFormLabel htmlFor="simulate-district">İlçe</CFormLabel>
                <CFormInput id="simulate-district" size="sm" value={draft.district} onChange={event => patch({ district: event.target.value })} />
              </div>
            </div>
            <div>
              <CFormLabel htmlFor="simulate-cargo">Kargo kodu</CFormLabel>
              <CFormInput id="simulate-cargo" size="sm" value={draft.cargoTrackingCode} onChange={event => patch({ cargoTrackingCode: event.target.value })} />
            </div>
          </div>
        )}
      />

      <ErpQuickModal
        visible={preview !== null}
        size="lg"
        title="Kargo Barkodu Önizleme"
        subtitle={preview ? `${preview.length} sipariş` : undefined}
        onClose={() => setPreview(null)}
        footer={(
          <>
            <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setPreview(null)}>Kapat</CButton>
            <CButton id="order-print" type="button" size="sm" color="primary" onClick={() => window.print()}>
              <Printer size={14} aria-hidden="true" />
              <span>Yazdır</span>
            </CButton>
          </>
        )}
      >
        <div id="cargo-preview" className="d-grid gap-2" style={{ gridTemplateColumns: 'repeat(auto-fill, minmax(220px, 1fr))' }}>
          {(preview ?? []).map(order => (
            <article key={order.id} className="border rounded p-2 d-flex flex-column gap-1">
              <strong className="font-monospace">{order.cargoTrackingCode || order.orderNumber}</strong>
              <span>{order.customerName}</span>
              <small className="text-body-secondary">{place(order) || 'Adres yok'}</small>
              <small className="text-body-secondary">{channelLabels[order.channel] ?? order.channel} · {order.orderNumber}</small>
            </article>
          ))}
        </div>
      </ErpQuickModal>

      {manualOpen && <ManualOrderModal onClose={() => setManualOpen(false)} onCreated={() => { setMessage('Manuel sipariş taslak olarak havuza alındı.'); reloadNew(); }} />}
      {excelOpen && <ExcelImportModal onClose={() => setExcelOpen(false)} onImported={count => { setMessage(`${count} sipariş taslak olarak havuza alındı.`); reloadNew(); }} />}
    </>
  );
}
