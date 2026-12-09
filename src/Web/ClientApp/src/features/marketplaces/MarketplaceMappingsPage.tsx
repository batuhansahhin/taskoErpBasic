import { type FormEvent, useEffect, useState } from 'react';
import {
  CButton,
  CCol,
  CFormInput,
  CFormLabel,
  CFormSelect,
  CRow,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { Link2, ListOrdered, Package, Pencil, Plus } from 'lucide-react';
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
import { EntityLookupModal, productLookupColumns } from '../../shared/components/EntityLookupModal';
import { isString, usePreference } from '../../shared/storage/preferences';
import { type StockCardListItem, listStockCards } from '../inventory/api/inventoryApi';
import {
  type MarketplaceMapping,
  type MarketplaceSyncQueueItem,
  listMappings,
  listMappingSyncs,
  saveMapping,
} from './api/marketplaceApi';

type ChannelKey = 'Trendyol' | 'Hepsiburada' | 'Ciceksepeti';

const channels: [ChannelKey, string][] = [
  ['Trendyol', 'Trendyol'],
  ['Hepsiburada', 'Hepsiburada'],
  ['Ciceksepeti', 'Çiçeksepeti'],
];

type MappingFormState = Record<ChannelKey, { barcode: string; sku: string }>;
type SelectedProduct = { id: number; code: string; name: string; barcode?: string | null };

function emptyForm(): MappingFormState {
  return {
    Trendyol: { barcode: '', sku: '' },
    Hepsiburada: { barcode: '', sku: '' },
    Ciceksepeti: { barcode: '', sku: '' },
  };
}

function channelLabel(value: string) {
  return channels.find(([key]) => key === value)?.[1] ?? value;
}

function matches(row: MarketplaceMapping, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.code, row.name, row.externalBarcode, row.externalSku ?? '']
    .some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

export function MarketplaceMappingsPage() {
  const { formDisplayMode } = useUiPreferences();
  const [channelFilter, setChannelFilter, resetChannelFilter] = usePreference('filters.marketplaceMappings.channel', '', isString);
  const [mappings, setMappings] = useState<MarketplaceMapping[]>([]);
  const [queue, setQueue] = useState<MarketplaceSyncQueueItem[]>([]);
  const [search, setSearch] = useState('');
  const [selected, setSelected] = useState<SelectedProduct | null>(null);
  const [form, setForm] = useState<MappingFormState>(emptyForm);
  const [queueOpen, setQueueOpen] = useState(false);
  const [pickerOpen, setPickerOpen] = useState(false);
  const [pickerRows, setPickerRows] = useState<StockCardListItem[]>([]);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [saving, setSaving] = useState(false);

  const load = () => {
    Promise.all([listMappings(), listMappingSyncs()])
      .then(([rows, syncs]) => {
        setMappings(rows ?? []);
        setQueue(syncs ?? []);
      })
      .catch(reason => setError(errorText(reason)));
  };

  useEffect(load, []);

  useEffect(() => {
    if (!pickerOpen) return;
    listStockCards()
      .then(rows => setPickerRows(rows ?? []))
      .catch(reason => setError(errorText(reason)));
  }, [pickerOpen]);

  const openFor = (product: SelectedProduct) => {
    const next = emptyForm();
    mappings
      .filter(item => item.stockCardId === product.id)
      .forEach(item => {
        const key = item.channel as ChannelKey;
        if (next[key]) next[key] = { barcode: item.externalBarcode, sku: item.externalSku || '' };
      });
    setSelected(product);
    setForm(next);
    setFormError('');
    setMessage('');
  };

  const choose = (row: StockCardListItem) => {
    setPickerOpen(false);
    openFor({ id: row.id, code: row.code, name: row.name, barcode: row.barcode });
  };

  const close = () => {
    setSelected(null);
    setFormError('');
  };

  const save = async (event: FormEvent) => {
    event.preventDefault();
    if (!selected) return;
    setSaving(true);
    setFormError('');
    setMessage('');
    try {
      for (const [channel, values] of Object.entries(form)) {
        if (!values.barcode.trim()) continue;
        await saveMapping({
          stockCardId: selected.id,
          channel,
          externalSku: values.sku,
          externalBarcode: values.barcode,
        });
      }
      setMessage(`${selected.name} eşlemeleri kaydedildi.`);
      close();
      load();
    } catch (reason) {
      setFormError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const setField = (channel: ChannelKey, field: 'barcode' | 'sku', value: string) => {
    setForm(current => ({ ...current, [channel]: { ...current[channel], [field]: value } }));
  };

  const visibleRows = mappings
    .filter(row => !channelFilter || row.channel === channelFilter)
    .filter(row => matches(row, search.trim()));

  const activeFilters: ErpActiveFilterChip[] = channelFilter
    ? [{ key: 'channel', label: `Pazaryeri: ${channelLabel(channelFilter)}`, onRemove: resetChannelFilter }]
    : [];

  const columns: ErpListColumn<MarketplaceMapping>[] = [
    { key: 'code', label: 'Stok Kodu', locked: true, render: row => <span className="tasko-code-link">{row.code}</span> },
    { key: 'name', label: 'Ürün', locked: true, render: row => <strong>{row.name}</strong> },
    {
      key: 'channel',
      label: 'Pazaryeri',
      render: row => (
        <span className="d-inline-flex align-items-center gap-2">
          <span className={`tasko-brand-dot brand-${row.channel}`} aria-hidden="true" />
          <span>{channelLabel(row.channel)}</span>
        </span>
      ),
    },
    { key: 'barcode', label: 'Pazaryeri Barkodu', render: row => <span className="font-monospace">{row.externalBarcode}</span> },
    { key: 'sku', label: 'SKU', render: row => <span className="font-monospace">{row.externalSku || '—'}</span> },
    { key: 'qty', label: 'Son Adet', align: 'end', render: row => row.lastSyncedQuantity },
    { key: 'status', label: 'Durum', render: row => <ErpStatusBadge tone="info" label={row.syncStatus} /> },
  ];

  const showList = selected === null || formDisplayMode === 'drawer';

  return (
    <>
      {showList && (
        <ErpListView
          storageKey="marketplaceMappings"
          tableId="mapping-list"
          searchId="mapping-list-search"
          icon={<Link2 size={20} strokeWidth={2.1} />}
          title="Ürünü Pazaryerine Bağla"
          subtitle="Stok kartlarını pazaryeri barkod ve SKU kodlarıyla eşleştirin"
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Stok kodu, ürün, barkod veya SKU ara..."
          onSearchChange={setSearch}
          drawerFilters={(
            <div>
              <CFormLabel htmlFor="mapping-filter-channel">Pazaryeri</CFormLabel>
              <CFormSelect id="mapping-filter-channel" size="sm" value={channelFilter} onChange={event => setChannelFilter(event.target.value)}>
                <option value="">Tümü</option>
                {channels.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
              </CFormSelect>
            </div>
          )}
          activeFilters={activeFilters}
          onResetFilters={resetChannelFilter}
          headerActions={(
            <CButton id="mapping-pick" type="button" size="sm" color="primary" onClick={() => setPickerOpen(true)}>
              <Plus size={14} aria-hidden="true" />
              <span>Yeni Eşleme</span>
            </CButton>
          )}
          toolbar={(
            <CButton id="sync-queue-open" type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setQueueOpen(true)}>
              <ListOrdered size={14} aria-hidden="true" />
              <span>Senkronizasyon Kuyruğu ({queue.length})</span>
            </CButton>
          )}
          columns={columns}
          rows={visibleRows}
          rowKey={row => row.id}
          onRowClick={row => openFor({ id: row.stockCardId, code: row.code, name: row.name, barcode: row.barcode })}
          emptyText="Henüz pazaryeri eşleştirmesi yapılmadı."
          rowActions={row => [
            {
              key: 'edit',
              label: 'Değiştir',
              icon: <Pencil size={14} aria-hidden="true" />,
              onClick: () => openFor({ id: row.stockCardId, code: row.code, name: row.name, barcode: row.barcode }),
            },
          ]}
        />
      )}

      <ErpFormShell
        visible={selected !== null}
        icon={<Package size={18} aria-hidden="true" />}
        breadcrumb={['Satış Kanalları', 'Ürünü Pazaryerine Bağla']}
        title={selected?.name ?? 'Eşleme'}
        subtitle={selected ? `Stok barkodu: ${selected.barcode || 'yok'}` : undefined}
        codeBadge={selected?.code}
        formId="mapping-form"
        saveButtonId="mapping-save"
        onClose={close}
        onSubmit={save}
        error={formError}
        saving={saving}
        generalTab={(
          <div className="d-flex flex-column">
            <CRow className="g-3 pb-2 small fw-semibold text-body-secondary d-none d-md-flex">
              <CCol md={3}>Pazaryeri</CCol>
              <CCol md={5}>Pazaryeri Barkodu</CCol>
              <CCol md={4}>SKU</CCol>
            </CRow>
            {channels.map(([channel, label]) => (
              <CRow key={channel} className="g-3 align-items-center py-2 border-top">
                <CCol md={3} className="d-flex align-items-center gap-2">
                  <span className={`tasko-brand-dot brand-${channel}`} aria-hidden="true" />
                  <strong className="small">{label}</strong>
                </CCol>
                <CCol md={5}>
                  <CFormInput
                    id={`mapping-barcode-${channel}`}
                    size="sm"
                    aria-label={`${label} barkod`}
                    placeholder={`${label} barkodu`}
                    value={form[channel].barcode}
                    onChange={event => setField(channel, 'barcode', event.target.value)}
                  />
                </CCol>
                <CCol md={4}>
                  <CFormInput
                    id={`mapping-sku-${channel}`}
                    size="sm"
                    aria-label={`${label} sku`}
                    placeholder={`${label} SKU`}
                    value={form[channel].sku}
                    onChange={event => setField(channel, 'sku', event.target.value)}
                  />
                </CCol>
              </CRow>
            ))}
            <small className="text-body-secondary pt-2">Barkodu boş bırakılan pazaryeri için eşleme kaydedilmez.</small>
          </div>
        )}
      />

      <ErpQuickModal
        visible={queueOpen}
        size="lg"
        title="Senkronizasyon Kuyruğu"
        subtitle={`${queue.length} bekleyen stok gönderimi`}
        onClose={() => setQueueOpen(false)}
      >
        {queue.length === 0 ? (
          <p id="sync-queue" className="text-body-secondary mb-0">Senkronizasyon kuyruğu boş.</p>
        ) : (
          <CTable small hover responsive className="mb-0" id="sync-queue">
            <CTableHead>
              <CTableRow>
                <CTableHeaderCell>Ürün</CTableHeaderCell>
                <CTableHeaderCell className="text-end">Adet</CTableHeaderCell>
                <CTableHeaderCell className="text-end">Durum</CTableHeaderCell>
              </CTableRow>
            </CTableHead>
            <CTableBody>
              {queue.map(row => (
                <CTableRow key={row.id}>
                  <CTableDataCell><span className="tasko-code-link">{row.code}</span> · <strong>{row.name}</strong></CTableDataCell>
                  <CTableDataCell className="text-end">{row.quantity}</CTableDataCell>
                  <CTableDataCell className="text-end"><ErpStatusBadge tone="warning" label={row.status} /></CTableDataCell>
                </CTableRow>
              ))}
            </CTableBody>
          </CTable>
        )}
      </ErpQuickModal>

      {pickerOpen && (
        <EntityLookupModal
          title="Stok Kartı Seçiniz"
          dialogId="mapping-picker"
          titleId="mapping-picker-title"
          searchId="mapping-search"
          rows={pickerRows}
          columns={productLookupColumns}
          rowKey={row => row.id}
          searchText={row => [row.code, row.name, row.barcode].filter(Boolean).join(' ')}
          onClose={() => setPickerOpen(false)}
          onConfirm={choose}
        />
      )}
    </>
  );
}
