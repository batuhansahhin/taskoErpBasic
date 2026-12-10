import { useEffect, useMemo, useRef, useState, type FormEvent, type KeyboardEvent } from 'react';
import { CAlert, CButton, CCol, CFormInput, CFormLabel, CFormSelect, CRow, CTable } from '@coreui/react';
import { CheckCircle2, Download, Eye, FileSpreadsheet, Plus, Trash2, Upload } from 'lucide-react';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import { ErpFormShell, type ErpListColumn, ErpListView, ErpStatusBadge } from '../../shared/components/coreui';
import { errorText } from '../../shared/api/httpClient';
import {
  type StockEntryCardLookup,
  type StockEntryDetail,
  type StockEntryExcelError,
  type StockEntryListItem,
  type StockEntryLookups,
  downloadStockEntryExcelTemplate,
  getStockEntry,
  getStockEntryLookups,
  listStockEntries,
  parseStockEntryExcel,
  postStockEntry,
  recordCountBatch,
} from './api/inventoryApi';

type CountLine = { stockCardId: number; counted: string };

const emptyLookups: StockEntryLookups = { warehouses: [], stockCards: [], suppliers: [] };

function qty(value: number) {
  return value.toLocaleString('tr-TR', { maximumFractionDigits: 4 });
}

function signed(value: number) {
  if (value > 0) return `+${qty(value)}`;
  if (value < 0) return `−${qty(Math.abs(value))}`;
  return qty(0);
}

function diffClass(value: number) {
  return value > 0 ? 'text-success' : value < 0 ? 'text-danger' : '';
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
  const fileRef = useRef<HTMLInputElement>(null);
  const [rows, setRows] = useState<StockEntryListItem[]>([]);
  const [lookups, setLookups] = useState<StockEntryLookups>(emptyLookups);
  const [search, setSearch] = useState('');
  const [open, setOpen] = useState(false);
  const [warehouseId, setWarehouseId] = useState('');
  const [lines, setLines] = useState<CountLine[]>([]);
  // Excel birleştirmesi güncel satırları await sonrasında okur; sayaç setState güncelleyicisinin dışında hesaplanır.
  const linesRef = useRef<CountLine[]>([]);
  useEffect(() => {
    linesRef.current = lines;
  }, [lines]);
  const [barcode, setBarcode] = useState('');
  const [selectedCard, setSelectedCard] = useState('');
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);
  const [excelErrors, setExcelErrors] = useState<StockEntryExcelError[]>([]);
  const [excelInfo, setExcelInfo] = useState('');
  const [detail, setDetail] = useState<StockEntryDetail | null>(null);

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
    setExcelErrors([]);
    setExcelInfo('');
    setOpen(true);
    try {
      const next = await getStockEntryLookups();
      setLookups(next);
      setWarehouseId(next.warehouses[0] ? String(next.warehouses[0].id) : '');
    } catch (reason) {
      setFormError(errorText(reason));
    }
  };

  /** Excel'deki sayılan miktarlar satırlara eklenir; aynı ürün birden çok satırda (örn. farklı raflar) ise miktarlar toplanır. */
  const importExcel = async (file: File) => {
    if (!open) await openNew();
    setSaving(true);
    setFormError('');
    setExcelErrors([]);
    setExcelInfo('');
    try {
      const result = await parseStockEntryExcel(file, 'count');
      let merged = 0;
      const next = [...linesRef.current];
      for (const row of result.lines) {
        const index = next.findIndex(line => line.stockCardId === row.stockCardId);
        if (index >= 0) {
          merged += 1;
          next[index] = { ...next[index], counted: String(Number(next[index].counted || 0) + row.quantity) };
        } else {
          next.push({ stockCardId: row.stockCardId, counted: String(row.quantity) });
        }
      }
      linesRef.current = next;
      setLines(next);
      setExcelErrors(result.errors);
      const parts = [`${result.lines.length} satır aktarıldı`];
      if (merged > 0) parts.push(`${merged} satır aynı ürünle birleşti (sayılan miktar toplandı)`);
      if (result.errors.length > 0) parts.push(`${result.errors.length} satır hatalı, aktarılmadı`);
      setExcelInfo(`${parts.join(' · ')}.`);
    } catch (reason) {
      setFormError(errorText(reason));
    } finally {
      setSaving(false);
      if (fileRef.current) fileRef.current.value = '';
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

  const inspect = async (row: StockEntryListItem) => {
    setError('');
    try {
      setDetail(await getStockEntry(row.id));
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const post = async (row: Pick<StockEntryListItem, 'id' | 'documentNo'>) => {
    setError('');
    setMessage('');
    try {
      await postStockEntry(row.id);
      setMessage(`${row.documentNo} işlendi.`);
      setDetail(null);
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
      key: 'surplus',
      label: 'Fazla (+)',
      align: 'end',
      render: row => <span className={diffClass(row.inQuantity)}>{signed(row.inQuantity)}</span>,
      sortValue: row => row.inQuantity,
    },
    {
      key: 'shortage',
      label: 'Eksik (−)',
      align: 'end',
      render: row => <span className={diffClass(-row.outQuantity)}>{signed(-row.outQuantity)}</span>,
      sortValue: row => row.outQuantity,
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
  const showList = (!open && !detail) || formDisplayMode === 'drawer';
  const lineSign = (line: StockEntryDetail['lines'][number]) => line.movementSign ?? detail?.movementSign ?? 1;
  const detailIn = detail?.lines.filter(line => lineSign(line) > 0).reduce((sum, line) => sum + line.quantity, 0) ?? 0;
  const detailOut = detail?.lines.filter(line => lineSign(line) < 0).reduce((sum, line) => sum + line.quantity, 0) ?? 0;
  const detailValue = detail?.lines.reduce((sum, line) => sum + lineSign(line) * line.quantity * line.unitCost, 0) ?? 0;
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
            <>
            <CButton
              id="stock-count-list-excel-template"
              type="button"
              size="sm"
              color="light"
              className="tasko-btn-outline"
              onClick={() => downloadStockEntryExcelTemplate('count').catch(reason => setError(errorText(reason)))}
            >
              <Download size={14} aria-hidden="true" />
              <span>Taslak Excel İndir</span>
            </CButton>
            <CButton
              id="stock-count-list-excel-import"
              type="button"
              size="sm"
              color="light"
              className="tasko-btn-outline"
              disabled={saving}
              onClick={() => fileRef.current?.click()}
            >
              <Upload size={14} aria-hidden="true" />
              <span>Excel'den İçeri Al</span>
            </CButton>
            <CButton id="stock-count-new" type="button" size="sm" color="primary" onClick={openNew}>
              <Plus size={14} aria-hidden="true" />
              <span>Yeni Sayım</span>
            </CButton>
            </>
          )}
          columns={columns}
          rows={visibleRows}
          rowKey={row => row.id}
          exportFileName="sayimlar"
          emptyText="Sayım fişi yok."
          rowActions={row => [
            {
              key: 'inspect',
              label: 'İncele',
              icon: <Eye size={14} aria-hidden="true" />,
              onClick: () => inspect(row),
            },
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
        subtitle="Sayılan miktarları girin veya Excel şablonu ile toplu içeri aktarın; fark taslak sayım fişi olarak oluşur."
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

            <div className="d-flex flex-wrap align-items-center justify-content-between gap-2">
              <span className="small fw-semibold">Satırlar</span>
              <div className="d-flex flex-wrap gap-2">
            <CButton
              id="stock-count-form-excel-template"
              type="button"
              size="sm"
              color="light"
              className="tasko-btn-outline"
              onClick={() => downloadStockEntryExcelTemplate('count').catch(reason => setError(errorText(reason)))}
            >
              <Download size={14} aria-hidden="true" />
              <span>Taslak Excel İndir</span>
            </CButton>
            <CButton
              id="stock-count-form-excel-import"
              type="button"
              size="sm"
              color="light"
              className="tasko-btn-outline"
              disabled={saving}
              onClick={() => fileRef.current?.click()}
            >
              <Upload size={14} aria-hidden="true" />
              <span>Excel'den İçeri Al</span>
            </CButton>
              </div>
            </div>

            {excelInfo && (
              <CAlert id="stock-count-excel-info" color={excelErrors.length > 0 ? 'warning' : 'success'} className="mb-0 py-2 small" dismissible onClose={() => { setExcelInfo(''); setExcelErrors([]); }}>
                <FileSpreadsheet size={14} className="me-1" aria-hidden="true" />
                {excelInfo}
                {excelErrors.length > 0 && (
                  <ul id="stock-count-excel-errors" className="mb-0 mt-1 ps-3" style={{ maxHeight: 160, overflowY: 'auto' }}>
                    {excelErrors.map(item => <li key={item.rowNumber}>{item.message}</li>)}
                  </ul>
                )}
              </CAlert>
            )}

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
                    <tr><td colSpan={5} className="text-body-secondary small">Barkod okutun, kart seçin veya Excel'den içeri alın.</td></tr>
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

      <ErpFormShell
        visible={detail !== null}
        breadcrumb={['Stok Yönetimi', 'Stok Hareketleri', 'Sayım']}
        title={detail ? `Sayım ${detail.documentNo}` : 'Sayım'}
        subtitle={detail ? `${new Date(detail.documentDate).toLocaleDateString('tr-TR')} · ${detail.warehouseName}` : undefined}
        codeBadge={detail?.documentNo}
        statusBadge={detail ? { tone: detail.status === 'Posted' ? 'success' : 'warning', label: detail.status === 'Posted' ? 'İşlendi' : 'Taslak' } : undefined}
        formId="stock-count-detail"
        readOnly
        onClose={() => setDetail(null)}
        onSubmit={event => event.preventDefault()}
        extraActions={detail && detail.status !== 'Posted' ? [{
          key: 'post',
          label: 'İşle',
          icon: <CheckCircle2 size={14} aria-hidden="true" />,
          onClick: () => post({ id: detail.id, documentNo: detail.documentNo }),
        }] : []}
        generalTab={(
          <div className="table-responsive">
            <CTable id="stock-count-detail-lines" small hover className="align-middle mb-0">
              <thead>
                <tr>
                  <th>Kod</th>
                  <th>Ad</th>
                  <th className="text-end">Fark</th>
                  <th className="text-end">Birim Maliyet</th>
                  <th className="text-end">Tutar</th>
                </tr>
              </thead>
              <tbody>
                {(detail?.lines ?? []).map((line, index) => {
                  const diff = lineSign(line) * line.quantity;
                  return (
                    <tr key={`${line.code}-${index}`}>
                      <td className="font-monospace">{line.code}</td>
                      <td>{line.name}</td>
                      <td className={`text-end fw-semibold ${diffClass(diff)}`}>{signed(diff)}</td>
                      <td className="text-end">{line.unitCost.toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}</td>
                      <td className={`text-end ${diffClass(diff)}`}>
                        {(diff * line.unitCost).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </CTable>
          </div>
        )}
        detailTab={(
          <dl id="stock-count-detail-summary" className="row small mb-0">
            <dt className="col-sm-5">Fazla çıkan (stoka girer)</dt>
            <dd className="col-sm-7 text-success">{signed(detailIn)}</dd>
            <dt className="col-sm-5">Eksik çıkan (stoktan düşer)</dt>
            <dd className="col-sm-7 text-danger">{signed(-detailOut)}</dd>
            <dt className="col-sm-5">Net miktar</dt>
            <dd className={`col-sm-7 ${diffClass(detailIn - detailOut)}`}>{signed(detailIn - detailOut)}</dd>
            <dt className="col-sm-5">Net tutar (TL)</dt>
            <dd className={`col-sm-7 ${diffClass(detailValue)}`}>
              {detailValue.toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}
            </dd>
          </dl>
        )}
      />

      {/* Tek dosya seçici: listedeki ve formdaki "Excel'den İçeri Al" bunu açar. */}
      <CFormInput
        id="stock-count-excel-file"
        ref={fileRef}
        type="file"
        size="sm"
        accept=".xlsx,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
        className="d-none"
        aria-label="Sayım Excel dosyası"
        onChange={event => {
          const file = event.target.files?.[0];
          if (file) importExcel(file);
        }}
      />
    </>
  );
}
