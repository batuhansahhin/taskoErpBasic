import { type FormEvent, useEffect, useState } from 'react';
import {
  CAlert,
  CButton,
  CCard,
  CCardBody,
  CCardFooter,
  CCol,
  CFormInput,
  CRow,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { Info, Link2, Package, Unlink } from 'lucide-react';
import { ErpPageHeader, ErpStatusBadge } from '../../shared/components/coreui';
import { errorText } from '../../shared/api/httpClient';
import { EntityLookupModal, productLookupColumns } from '../../shared/components/EntityLookupModal';
import { type StockCardListItem, listStockCards } from '../inventory/api/inventoryApi';
import { listMappings, listMappingSyncs, saveMapping } from './api/marketplaceApi';

type ChannelKey = 'Trendyol' | 'Hepsiburada' | 'Ciceksepeti';

const channels: [ChannelKey, string][] = [
  ['Trendyol', 'Trendyol'],
  ['Hepsiburada', 'Hepsiburada'],
  ['Ciceksepeti', 'Çiçeksepeti'],
];

type MappingFormState = Record<ChannelKey, { barcode: string; sku: string }>;

type MappingRow = {
  id: number;
  stockCardId: number;
  code: string;
  name: string;
  channel: string;
  externalBarcode: string;
  externalSku?: string | null;
  lastSyncedQuantity: number;
  syncStatus: string;
};

type SyncQueueRow = {
  id: number;
  code: string;
  name: string;
  quantity: number;
  status: string;
};

function emptyForm(): MappingFormState {
  return {
    Trendyol: { barcode: '', sku: '' },
    Hepsiburada: { barcode: '', sku: '' },
    Ciceksepeti: { barcode: '', sku: '' },
  };
}

export function MarketplaceMappingsPage() {
  const [mappings, setMappings] = useState<MappingRow[]>([]);
  const [queue, setQueue] = useState<SyncQueueRow[]>([]);
  const [selected, setSelected] = useState<StockCardListItem | null>(null);
  const [form, setForm] = useState<MappingFormState>(emptyForm);
  const [listTab, setListTab] = useState<'mappings' | 'queue'>('mappings');
  const [pickerOpen, setPickerOpen] = useState(false);
  const [pickerRows, setPickerRows] = useState<StockCardListItem[]>([]);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);

  const load = () => {
    Promise.all([listMappings(), listMappingSyncs()])
      .then(([rows, syncs]) => {
        setMappings((rows ?? []) as MappingRow[]);
        setQueue((syncs ?? []) as SyncQueueRow[]);
      })
      .catch(reason => setError(errorText(reason)));
  };

  useEffect(load, []);

  useEffect(() => {
    if (!pickerOpen) return undefined;
    listStockCards()
      .then(rows => setPickerRows(rows ?? []))
      .catch(reason => setError(errorText(reason)));
    return undefined;
  }, [pickerOpen]);

  const choose = (row: StockCardListItem) => {
    const next = emptyForm();
    mappings
      .filter(item => item.stockCardId === row.id)
      .forEach(item => {
        const key = item.channel as ChannelKey;
        if (next[key]) {
          next[key] = { barcode: item.externalBarcode, sku: item.externalSku || '' };
        }
      });
    setSelected(row);
    setForm(next);
    setPickerOpen(false);
    setMessage('');
    setError('');
  };

  const save = async (event: FormEvent) => {
    event.preventDefault();
    if (!selected) return;
    setSaving(true);
    setError('');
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
      load();
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="d-flex flex-column gap-3" style={{ maxWidth: '1200px' }}>
      <ErpPageHeader
        icon={<Link2 size={20} strokeWidth={2.1} />}
        title="Ürünü Pazaryerine Bağla"
        subtitle="Stok kartlarınızı pazaryeri barkod ve SKU kodlarıyla eşleştirin"
      />

      {error && <CAlert color="danger" className="mb-0 py-2 small">{error}</CAlert>}
      {message && <CAlert color="success" className="mb-0 py-2 small">{message}</CAlert>}

      <CCard className="tasko-cui-card">
        <form onSubmit={save}>
          <div className="tasko-toolbar" style={{ background: 'var(--cui-body-bg)' }}>
            <div className="d-flex align-items-center gap-3 flex-wrap">
              <CButton id="mapping-pick" type="button" color="primary" onClick={() => setPickerOpen(true)}>
                <Package size={16} style={{ color: 'var(--tasko-gold)' }} aria-hidden="true" />
                <span>Stoktan Ürün Seç</span>
              </CButton>
              <span id="mapping-summary" className="tasko-gold-pill">
                <Info size={14} aria-hidden="true" />
                <span>
                  {selected
                    ? `${selected.code} · ${selected.name} · ${selected.barcode || 'Barkod yok'}`
                    : 'Henüz ürün seçilmedi'}
                </span>
              </span>
            </div>
          </div>

          <CCardBody className="tasko-calm-form" id="mapping-form">
            <CRow className="g-3 pb-2 small fw-semibold text-body-secondary d-none d-md-flex">
              <CCol md={3}>Pazaryeri Kanalı</CCol>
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
                    aria-label={`${label} barkod`}
                    placeholder={`${label} barkodunu girin`}
                    value={form[channel].barcode}
                    onChange={event => setForm(current => ({
                      ...current,
                      [channel]: { ...current[channel], barcode: event.target.value },
                    }))}
                  />
                </CCol>
                <CCol md={4}>
                  <CFormInput
                    id={`mapping-sku-${channel}`}
                    aria-label={`${label} sku`}
                    placeholder={`${label} SKU kodu`}
                    value={form[channel].sku}
                    onChange={event => setForm(current => ({
                      ...current,
                      [channel]: { ...current[channel], sku: event.target.value },
                    }))}
                  />
                </CCol>
              </CRow>
            ))}
          </CCardBody>

          <CCardFooter className="tasko-card-action-bar">
            <CButton id="mapping-save" type="submit" color="primary" disabled={!selected || saving}>
              Kaydet
            </CButton>
          </CCardFooter>
        </form>
      </CCard>

      <CCard className="tasko-cui-card">
        <div className="tasko-underline-tabs" role="tablist">
          <button
            type="button"
            role="tab"
            aria-selected={listTab === 'mappings'}
            className={listTab === 'mappings' ? 'is-active' : undefined}
            onClick={() => setListTab('mappings')}
          >
            Kayıtlı Eşlemeler ({mappings.length})
          </button>
          <button
            type="button"
            role="tab"
            aria-selected={listTab === 'queue'}
            className={listTab === 'queue' ? 'is-active' : undefined}
            onClick={() => setListTab('queue')}
          >
            Senkronizasyon Kuyruğu ({queue.length})
          </button>
        </div>

        {listTab === 'mappings' && (
          mappings.length === 0 ? (
            <div className="tasko-empty-state" id="mapping-list">
              <span className="empty-icon" aria-hidden="true">
                <Unlink size={20} />
              </span>
              <span>Henüz pazaryeri eşleştirmesi yapılmadı</span>
            </div>
          ) : (
            <CTable hover responsive className="tasko-cui-table mb-0" id="mapping-list">
              <CTableHead>
                <CTableRow>
                  <CTableHeaderCell>Ürün</CTableHeaderCell>
                  <CTableHeaderCell>Pazaryeri</CTableHeaderCell>
                  <CTableHeaderCell>Pazaryeri Barkodu</CTableHeaderCell>
                  <CTableHeaderCell>SKU</CTableHeaderCell>
                  <CTableHeaderCell>Son Adet</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Durum</CTableHeaderCell>
                </CTableRow>
              </CTableHead>
              <CTableBody>
                {mappings.map(row => (
                  <CTableRow key={row.id}>
                    <CTableDataCell>
                      <span className="tasko-code-link">{row.code}</span> · <strong>{row.name}</strong>
                    </CTableDataCell>
                    <CTableDataCell>
                      <span className="d-inline-flex align-items-center gap-2">
                        <span className={`tasko-brand-dot brand-${row.channel}`} aria-hidden="true" />
                        <span>{row.channel}</span>
                      </span>
                    </CTableDataCell>
                    <CTableDataCell className="font-monospace">{row.externalBarcode}</CTableDataCell>
                    <CTableDataCell className="font-monospace">{row.externalSku || '—'}</CTableDataCell>
                    <CTableDataCell>{row.lastSyncedQuantity}</CTableDataCell>
                    <CTableDataCell className="text-end">
                      <ErpStatusBadge tone="info" label={row.syncStatus} />
                    </CTableDataCell>
                  </CTableRow>
                ))}
              </CTableBody>
            </CTable>
          )
        )}

        {listTab === 'queue' && (
          queue.length === 0 ? (
            <div className="tasko-empty-state" id="sync-queue">
              <span className="empty-icon" aria-hidden="true">
                <Link2 size={20} />
              </span>
              <span>Senkronizasyon kuyruğu boş</span>
            </div>
          ) : (
            <CTable hover responsive className="tasko-cui-table mb-0" id="sync-queue">
              <CTableHead>
                <CTableRow>
                  <CTableHeaderCell>Ürün</CTableHeaderCell>
                  <CTableHeaderCell>Adet</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Durum</CTableHeaderCell>
                </CTableRow>
              </CTableHead>
              <CTableBody>
                {queue.map(row => (
                  <CTableRow key={row.id}>
                    <CTableDataCell>
                      <span className="tasko-code-link">{row.code}</span> · <strong>{row.name}</strong>
                    </CTableDataCell>
                    <CTableDataCell>{row.quantity}</CTableDataCell>
                    <CTableDataCell className="text-end">
                      <ErpStatusBadge tone="warning" label={row.status} />
                    </CTableDataCell>
                  </CTableRow>
                ))}
              </CTableBody>
            </CTable>
          )
        )}
      </CCard>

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
    </div>
  );
}
