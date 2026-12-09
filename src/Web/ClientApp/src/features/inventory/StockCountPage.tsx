import { useEffect, useMemo, useRef, useState, type FormEvent, type KeyboardEvent } from 'react';
import { CButton, CCol, CFormInput, CFormLabel, CFormSelect, CRow, CTable } from '@coreui/react';
import { CheckCircle2, Plus, Trash2 } from 'lucide-react';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import { ErpFormShell, type ErpListColumn, ErpListView, ErpStatusBadge } from '../../shared/components/coreui';
import { errorText } from '../../shared/api/httpClient';
import {
  type StockEntryCardLookup,
  type StockEntryListItem,
  type StockEntryLookups,
  getStockEntryLookups,
  listStockEntries,
  postStockEntry,
  recordCountBatch,
} from './api/inventoryApi';

type CountLine = { stockCardId: number; counted: string };

const emptyLookups: StockEntryLookups = { warehouses: [], stockCards: [], suppliers: [] };

function qty(value: number) {
  return value.toLocaleString('tr-TR', { maximumFractionDigits: 4 });
}

function matches(row: StockEntryListItem, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.documentNo, row.warehouseName].some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

/** Sayım: depo bazında sayılan miktar girilir; fiili − kayıtlı farkı tek sayım farkı fişi olarak oluşur, İşle ile stoka yazılır. */
export function StockCountPage() {
  const { formDisplayMode } = useUiPreferences();
  const barcodeRef = useRef<HTMLInputElement>(null);
  const [rows, setRows] = useState<StockEntryListItem[]>([]);
  const [lookups, setLookups] = useState<StockEntryLookups>(emptyLookups);
  const [search, setSearch] = useState('');
  const [open, setOpen] = useState(false);
  const [warehouseId, setWarehouseId] = useState('');
  const [lines, setLines] = useState<CountLine[]>([]);
  const [barcode, setBarcode] = useState('');
  const [selectedCard, setSelectedCard] = useState('');
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const load = () => listStockEntries('CountDiff').then(setRows).catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
  }, []);

  const cards = useMemo(() => new Map(lookups.stockCards.map(card => [card.id, card])), [lookups]);

  const recorded = (card: StockEntryCardLookup | undefined) =>
    card?.balances.find(balance => balance.warehouseId === Number(warehouseId))?.quantity ?? 0;

  const openNew = async () => {
    setFormError('');
    setMessage('');
    setLines([]);
    setBarcode('');
    setSelectedCard('');
    setOpen(true);
    try {
      const next = await getStockEntryLookups();
      setLookups(next);
      setWarehouseId(next.warehouses[0] ? String(next.warehouses[0].id) : '');
    } catch (reason) {
      setFormError(errorText(reason));
    }
  };

  const close = () => {
    setOpen(false);
    setLines([]);
    setFormError('');
  };

  const addCard = (stockCardId: number) => {
    setLines(current => current.some(line => line.stockCardId === stockCardId)
      ? current.map(line => line.stockCardId === stockCardId ? { ...line, counted: String(Number(line.counted || 0) + 1) } : line)
      : [...current, { stockCardId, counted: '1' }]);
  };

  const onBarcodeKey = (event: KeyboardEvent<HTMLInputElement>) => {
    if (event.key !== 'Enter') return;
    event.preventDefault();
    const code = barcode.trim().toLocaleLowerCase('tr-TR');
    if (!code) return;
    const card = lookups.stockCards.find(item =>
      [item.barcode, ...item.barcodes].some(value => value?.toLocaleLowerCase('tr-TR') === code)
      || item.code.toLocaleLowerCase('tr-TR') === code);
    if (!card) {
      setFormError(`Barkod bulunamadı: ${barcode.trim()}`);
      return;
    }
    setFormError('');
    addCard(card.id);
    setBarcode('');
    barcodeRef.current?.focus();
  };

  const save = async (event: FormEvent) => {
    event.preventDefault();
    if (!warehouseId || lines.length === 0) {
      setFormError('Depo seçin ve en az bir sayım satırı ekleyin.');
      return;
    }
    setSaving(true);
    setFormError('');
    try {
      const result = await recordCountBatch({
        warehouseId: Number(warehouseId),
        lines: lines.map(line => ({ stockCardId: line.stockCardId, countedQuantity: Number(line.counted || 0) })),
      });
      setMessage(`${result[0]?.documentNo ?? 'Sayım'} farkı taslak olarak oluştu. Stoka yazmak için İşle'yi kullanın.`);
      close();
      await load();
    } catch (reason) {
      setFormError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const post = async (row: StockEntryListItem) => {
    setError('');
    setMessage('');
    try {
      await postStockEntry(row.id);
      setMessage(`${row.documentNo} işlendi.`);
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const columns: ErpListColumn<StockEntryListItem>[] = [
    {
      key: 'documentNo',
      label: 'Belge No',
      locked: true,
      render: row => <span className="tasko-code-link">{row.documentNo}</span>,
      sortValue: row => row.documentNo,
      filter: { type: 'text', value: row => row.documentNo },
    },
    {
      key: 'documentDate',
      label: 'Tarih',
      render: row => new Date(row.documentDate).toLocaleDateString('tr-TR'),
      sortValue: row => row.documentDate,
    },
    {
      key: 'warehouse',
      label: 'Depo',
      render: row => row.warehouseName,
      sortValue: row => row.warehouseName,
      filter: { type: 'text', value: row => row.warehouseName },
    },
    {
      key: 'quantity',
      label: 'Fark Miktarı',
      align: 'end',
      render: row => qty(row.totalQuantity),
      sortValue: row => row.totalQuantity,
    },
    {
      key: 'status',
      label: 'Durum',
      render: row => (
        <ErpStatusBadge tone={row.status === 'Posted' ? 'success' : 'warning'} label={row.status === 'Posted' ? 'İşlendi' : 'Taslak'} />
      ),
      sortValue: row => (row.status === 'Posted' ? 'İşlendi' : 'Taslak'),
      filter: { type: 'text', value: row => (row.status === 'Posted' ? 'İşlendi' : 'Taslak') },
    },
  ];

  const visibleRows = rows.filter(row => matches(row, search.trim()));
  const showList = !open || formDisplayMode === 'drawer';
  const addable = lookups.stockCards.filter(card => !lines.some(line => line.stockCardId === card.id));

  return (
    <>
      {showList && (
        <ErpListView
          storageKey="stock-counts"
          tableId="stock-count-list"
          searchId="stock-count-search"
          icon={null}
          title="Sayım"
          subtitle="Depo bazında sayım; fiili ve kayıtlı miktar farkı sayım farkı fişi olur"
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Belge no veya depo ara..."
          onSearchChange={setSearch}
          headerActions={(
            <CButton id="stock-count-new" type="button" size="sm" color="primary" onClick={openNew}>
              <Plus size={14} aria-hidden="true" />
              <span>Yeni Sayım</span>
            </CButton>
          )}
          columns={columns}
          rows={visibleRows}
          rowKey={row => row.id}
          exportFileName="sayimlar"
          emptyText="Sayım fişi yok."
          rowActions={row => [
            {
              key: 'post',
              label: row.status === 'Posted' ? 'İşlendi' : 'İşle',
              icon: <CheckCircle2 size={14} aria-hidden="true" />,
              disabled: row.status === 'Posted',
              onClick: () => post(row),
            },
          ]}
        />
      )}

      <ErpFormShell
        visible={open}
        breadcrumb={['Stok Yönetimi', 'Stok Hareketleri', 'Sayım']}
        title="Yeni Sayım"
        subtitle="Sayılan miktarları girin; fark taslak sayım fişi olarak oluşur."
        formId="stock-count-form"
        saveButtonId="stock-count-save"
        saveLabel="Sayım Farkını Oluştur"
        saveDisabled={lines.length === 0}
        onClose={close}
        onSubmit={save}
        error={formError}
        saving={saving}
        generalTab={(
          <div className="d-flex flex-column gap-3">
            <CRow className="g-3">
              <CCol md={6}>
                <CFormLabel htmlFor="stock-count-warehouse">Depo</CFormLabel>
                <CFormSelect
                  id="stock-count-warehouse"
                  size="sm"
                  required
                  value={warehouseId}
                  onChange={event => setWarehouseId(event.target.value)}
                >
                  {lookups.warehouses.map(warehouse => (
                    <option key={warehouse.id} value={warehouse.id}>{warehouse.title}</option>
                  ))}
                </CFormSelect>
              </CCol>
              <CCol md={6}>
                <CFormLabel htmlFor="stock-count-barcode">Barkod veya Kod</CFormLabel>
                <CFormInput
                  ref={barcodeRef}
                  id="stock-count-barcode"
                  size="sm"
                  placeholder="Okutun ve Enter'a basın"
                  value={barcode}
                  onChange={event => setBarcode(event.target.value)}
                  onKeyDown={onBarcodeKey}
                />
              </CCol>
              <CCol md={9}>
                <CFormLabel htmlFor="stock-count-card">Kart</CFormLabel>
                <CFormSelect
                  id="stock-count-card"
                  size="sm"
                  value={selectedCard}
                  onChange={event => setSelectedCard(event.target.value)}
                >
                  <option value="">Kart seçin</option>
                  {addable.map(card => (
                    <option key={card.id} value={card.id}>{card.code} — {card.name}</option>
                  ))}
                </CFormSelect>
              </CCol>
              <CCol md={3} className="d-flex align-items-end">
                <CButton
                  id="stock-count-add"
                  type="button"
                  size="sm"
                  color="secondary"
                  variant="outline"
                  disabled={!selectedCard}
                  onClick={() => {
                    addCard(Number(selectedCard));
                    setSelectedCard('');
                  }}
                >
                  <Plus size={14} aria-hidden="true" />
                  <span>Satır Ekle</span>
                </CButton>
              </CCol>
            </CRow>

            <div className="table-responsive">
              <CTable id="stock-count-lines" small hover className="align-middle mb-0">
                <thead>
                  <tr>
                    <th>Kod</th>
                    <th>Ad</th>
                    <th className="text-end">Kayıtlı</th>
                    <th className="text-end" style={{ width: 140 }}>Sayılan</th>
                    <th style={{ width: 48 }} aria-label="Sil" />
                  </tr>
                </thead>
                <tbody>
                  {lines.length === 0 ? (
                    <tr><td colSpan={5} className="text-body-secondary small">Barkod okutun veya kart seçin.</td></tr>
                  ) : lines.map(line => {
                    const card = cards.get(line.stockCardId);
                    return (
                      <tr key={line.stockCardId}>
                        <td className="font-monospace">{card?.code}</td>
                        <td>{card?.name}</td>
                        <td className="text-end">{qty(recorded(card))}</td>
                        <td>
                          <CFormInput
                            size="sm"
                            type="number"
                            min="0"
                            step="0.0001"
                            aria-label={`${card?.name ?? ''} sayılan miktar`}
                            value={line.counted}
                            onChange={event => setLines(current => current.map(item =>
                              item.stockCardId === line.stockCardId ? { ...item, counted: event.target.value } : item))}
                          />
                        </td>
                        <td>
                          <CButton
                            type="button"
                            size="sm"
                            color="danger"
                            variant="ghost"
                            aria-label="Satırı sil"
                            onClick={() => setLines(current => current.filter(item => item.stockCardId !== line.stockCardId))}
                          >
                            <Trash2 size={14} aria-hidden="true" />
                          </CButton>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </CTable>
            </div>
          </div>
        )}
        detailTab={(
          <div className="d-flex flex-column gap-2">
            <p className="small text-body-secondary mb-0">
              Fazla çıkan miktar depo ortalama maliyetiyle (ortalama yoksa kartın alış fiyatıyla) girer; eksik çıkan miktar
              ortalama maliyetle düşer. Farkı olmayan satırlar fişe yazılmaz.
            </p>
            <div className="table-responsive">
              <CTable id="stock-count-summary" small className="align-middle mb-0">
                <thead>
                  <tr>
                    <th>Kart</th>
                    <th className="text-end">Kayıtlı</th>
                    <th className="text-end">Sayılan</th>
                    <th className="text-end">Fark</th>
                  </tr>
                </thead>
                <tbody>
                  {lines.map(line => {
                    const card = cards.get(line.stockCardId);
                    const diff = Number(line.counted || 0) - recorded(card);
                    return (
                      <tr key={line.stockCardId}>
                        <td>{card?.code} — {card?.name}</td>
                        <td className="text-end">{qty(recorded(card))}</td>
                        <td className="text-end">{qty(Number(line.counted || 0))}</td>
                        <td className={`text-end ${diff > 0 ? 'text-success' : diff < 0 ? 'text-danger' : ''}`}>
                          {diff > 0 ? '+' : ''}{qty(diff)}
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </CTable>
            </div>
          </div>
        )}
      />
    </>
  );
}
