import { useEffect, useRef, useState, type FormEvent, type KeyboardEvent } from 'react';
import {
  CBadge,
  CButton,
  CCol,
  CFormInput,
  CFormLabel,
  CFormSelect,
  CFormTextarea,
  CRow,
  CTable,
} from '@coreui/react';
import { Banknote, CheckCircle2, CreditCard, Eye, Pencil, Plus, Save, ScanBarcode, Trash2 } from 'lucide-react';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import {
  type ErpFormExtraAction,
  ErpFormShell,
  type ErpListColumn,
  ErpListView,
} from '../../shared/components/coreui';
import { errorText } from '../../shared/api/httpClient';
import {
  type StoreSaleDetail,
  type StoreSaleForm,
  type StoreSaleInput,
  type StoreSaleItem,
  type StoreSaleListItem,
  type StoreSalePaymentMethod,
  createStoreSale,
  deleteStoreSale,
  getStoreSale,
  getStoreSaleForm,
  listStoreSales,
  postStoreSale,
  searchStoreSaleItems,
  updateStoreSale,
} from './api/storeSalesApi';

const methodLabels: Record<StoreSalePaymentMethod, string> = {
  Cash: 'Nakit',
  Card: 'Kart',
  Credit: 'Veresiye',
};

type LineDraft = {
  key: string;
  stockCardId: number;
  code: string;
  name: string;
  unitCode: string;
  isService: boolean;
  vatRate: number;
  available: number | null;
  quantity: string;
  unitPrice: string;
};

type PaymentDraft = {
  key: string;
  method: StoreSalePaymentMethod;
  accountId: number | null;
  amount: string;
};

type Draft = {
  documentDate: string;
  warehouseId: number | null;
  customerId: number | null;
  description: string;
  lines: LineDraft[];
  payments: PaymentDraft[];
};

type Editor = 'new' | { id: number; documentNo: string; posted: boolean; collections: string[] };

const emptyForm: StoreSaleForm = { warehouses: [], cashAccounts: [], bankAccounts: [], customers: [] };

let seed = 0;
const nextKey = () => `k-${++seed}`;

function today() {
  const now = new Date();
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
}

function money(value: number) {
  return value.toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

function num(value: string) {
  const parsed = Number(value.replace(',', '.'));
  return Number.isFinite(parsed) ? parsed : 0;
}

const round2 = (value: number) => Math.round(value * 100) / 100;

function lineTotal(line: LineDraft) {
  return round2(num(line.quantity) * num(line.unitPrice));
}

function lineVat(line: LineDraft) {
  return round2(lineTotal(line) * line.vatRate / (100 + line.vatRate));
}

function blankDraft(form: StoreSaleForm): Draft {
  return {
    documentDate: today(),
    warehouseId: form.defaultWarehouseId ?? null,
    customerId: null,
    description: '',
    lines: [],
    payments: [],
  };
}

function fromDetail(detail: StoreSaleDetail): Draft {
  return {
    documentDate: detail.documentDate,
    warehouseId: detail.warehouseId,
    customerId: detail.customerId ?? null,
    description: detail.description ?? '',
    lines: detail.lines.map(line => ({
      key: nextKey(),
      stockCardId: line.stockCardId,
      code: line.code,
      name: line.name,
      unitCode: line.unitCode,
      isService: line.isService,
      vatRate: line.vatRate,
      available: null,
      quantity: String(line.quantity),
      unitPrice: String(line.unitPrice),
    })),
    payments: detail.payments.map(payment => ({
      key: nextKey(),
      method: payment.method,
      accountId: payment.cashAccountId ?? payment.bankAccountId ?? null,
      amount: String(payment.amount),
    })),
  };
}

function toInput(draft: Draft, complete: boolean): StoreSaleInput {
  return {
    documentDate: draft.documentDate,
    warehouseId: draft.warehouseId ?? 0,
    customerId: draft.customerId,
    description: draft.description.trim() || null,
    lines: draft.lines.map(line => ({
      stockCardId: line.stockCardId,
      quantity: num(line.quantity),
      unitPrice: num(line.unitPrice),
      note: null,
    })),
    payments: draft.payments.map(payment => ({
      method: payment.method,
      amount: num(payment.amount),
      cashAccountId: payment.method === 'Cash' ? payment.accountId : null,
      bankAccountId: payment.method === 'Card' ? payment.accountId : null,
    })),
    complete,
  };
}

function matches(row: StoreSaleListItem, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.documentNo, row.customerName, row.warehouseName].some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

export function StoreSalesPage() {
  const { formDisplayMode } = useUiPreferences();
  const [rows, setRows] = useState<StoreSaleListItem[]>([]);
  const [form, setForm] = useState<StoreSaleForm>(emptyForm);
  const [search, setSearch] = useState('');
  const [editor, setEditor] = useState<Editor | null>(null);
  const [draft, setDraft] = useState<Draft>(blankDraft(emptyForm));
  const [tab, setTab] = useState('general');
  const [scan, setScan] = useState('');
  const [results, setResults] = useState<StoreSaleItem[]>([]);
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [formMessage, setFormMessage] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);
  const scanRef = useRef<HTMLInputElement>(null);

  const load = () => listStoreSales().then(setRows).catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
    getStoreSaleForm().then(setForm).catch(reason => setError(errorText(reason)));
  }, []);

  const readOnly = editor !== null && editor !== 'new' && editor.posted;
  const total = round2(draft.lines.reduce((sum, line) => sum + lineTotal(line), 0));
  const vatTotal = round2(draft.lines.reduce((sum, line) => sum + lineVat(line), 0));
  const paid = round2(draft.payments.reduce((sum, payment) => sum + num(payment.amount), 0));
  const remaining = round2(total - paid);

  const resetForm = () => {
    setFormError('');
    setFormMessage('');
    setScan('');
    setResults([]);
    setTab('general');
  };

  const openNew = () => {
    resetForm();
    setMessage('');
    setDraft(blankDraft(form));
    setEditor('new');
    window.setTimeout(() => scanRef.current?.focus(), 50);
  };

  const openExisting = async (row: StoreSaleListItem) => {
    setError('');
    setMessage('');
    resetForm();
    try {
      const detail = await getStoreSale(row.id);
      setDraft(fromDetail(detail));
      setEditor({ id: detail.id, documentNo: detail.documentNo, posted: detail.status === 'Posted', collections: detail.collectionDocumentNos });
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const close = () => {
    setEditor(null);
    resetForm();
  };

  /** Aynı kart tekrar okutulursa miktar bir artar. */
  const addItem = (item: StoreSaleItem) => {
    setDraft(current => {
      const existing = current.lines.find(line => line.stockCardId === item.stockCardId);
      if (existing) {
        return {
          ...current,
          lines: current.lines.map(line => (line.key === existing.key
            ? { ...line, quantity: String(num(line.quantity) + 1), available: item.available ?? line.available }
            : line)),
        };
      }
      return {
        ...current,
        lines: [...current.lines, {
          key: nextKey(),
          stockCardId: item.stockCardId,
          code: item.code,
          name: item.name,
          unitCode: item.unitCode,
          isService: item.isService,
          vatRate: item.vatRate,
          available: item.available ?? null,
          quantity: '1',
          unitPrice: String(item.unitPrice),
        }],
      };
    });
    setScan('');
    setResults([]);
    setFormMessage('');
    scanRef.current?.focus();
  };

  const runScan = async () => {
    const term = scan.trim();
    if (!term) return;
    setFormError('');
    setFormMessage('');
    try {
      const found = await searchStoreSaleItems(term, draft.warehouseId);
      if (found.length === 1) {
        addItem(found[0]);
      } else if (found.length === 0) {
        setResults([]);
        setFormMessage(`"${term}" için aktif stok veya hizmet kartı bulunamadı.`);
      } else {
        setResults(found);
      }
    } catch (reason) {
      setFormError(errorText(reason));
    }
  };

  const onScanKey = (event: KeyboardEvent<HTMLInputElement>) => {
    if (event.key === 'Enter') {
      event.preventDefault();
      runScan();
    }
  };

  const patchLine = (key: string, patch: Partial<LineDraft>) => {
    setDraft(current => ({ ...current, lines: current.lines.map(line => (line.key === key ? { ...line, ...patch } : line)) }));
  };

  const patchPayment = (key: string, patch: Partial<PaymentDraft>) => {
    setDraft(current => ({ ...current, payments: current.payments.map(payment => (payment.key === key ? { ...payment, ...patch } : payment)) }));
  };

  const defaultAccount = (method: StoreSalePaymentMethod) => {
    if (method === 'Cash') return form.defaultCashAccountId ?? null;
    if (method === 'Card') return form.defaultBankAccountId ?? null;
    return null;
  };

  /** Kalan tutarı seçilen ödeme tipine ekler; aynı tip ve hesap varsa üstüne yazar. */
  const payRemaining = (method: StoreSalePaymentMethod) => {
    if (remaining <= 0) return;
    setDraft(current => {
      const accountId = defaultAccount(method);
      const same = current.payments.find(payment => payment.method === method && payment.accountId === accountId);
      if (same) {
        return {
          ...current,
          payments: current.payments.map(payment => (payment.key === same.key
            ? { ...payment, amount: String(round2(num(payment.amount) + remaining)) }
            : payment)),
        };
      }
      return { ...current, payments: [...current.payments, { key: nextKey(), method, accountId, amount: String(remaining) }] };
    });
  };

  const validate = (complete: boolean): { text: string; tab?: string } | null => {
    if (!draft.warehouseId) return { text: 'Depo seçilmeli.' };
    if (draft.lines.length === 0) return { text: 'Barkod okutun veya ürün arayın; satışta en az bir satır olmalı.' };
    if (draft.lines.some(line => num(line.quantity) <= 0)) return { text: 'Miktar sıfırdan büyük olmalı.' };
    if (draft.lines.some(line => num(line.unitPrice) < 0)) return { text: 'Fiyat negatif olamaz.' };
    if (draft.payments.some(payment => num(payment.amount) <= 0)) return { text: 'Ödeme tutarı sıfırdan büyük olmalı.', tab: 'detail' };
    if (draft.payments.some(payment => payment.method !== 'Credit' && !payment.accountId)) {
      return { text: 'Nakit ödemede kasa, kart ödemesinde banka hesabı seçilmeli.', tab: 'detail' };
    }
    if (draft.payments.some(payment => payment.method === 'Credit') && !draft.customerId) {
      return { text: 'Veresiye satışta müşteri seçilmeli.' };
    }
    if (complete) {
      if (draft.payments.length === 0) return { text: 'Satışı tamamlamak için ödemeyi girin.', tab: 'detail' };
      if (remaining !== 0) return { text: `Ödemeler toplamı (${money(paid)}) satış tutarına (${money(total)}) eşit olmalı.`, tab: 'detail' };
    }
    return null;
  };

  const save = async (complete: boolean) => {
    if (!editor || readOnly) return;
    const problem = validate(complete);
    if (problem) {
      setFormError(problem.text);
      if (problem.tab) setTab(problem.tab);
      return;
    }
    setSaving(true);
    setFormError('');
    try {
      const input = toInput(draft, complete);
      const saved = editor === 'new' ? await createStoreSale(input) : await updateStoreSale(editor.id, input);
      setMessage(saved.posted
        ? `${saved.documentNo} satışı tamamlandı: stok düştü, ödemeler kasa/bankaya ve cariye işlendi.`
        : `${saved.documentNo} taslak olarak kaydedildi.`);
      close();
      await load();
    } catch (reason) {
      setFormError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const submit = (event: FormEvent) => {
    event.preventDefault();
    save(true);
  };

  const post = async (id: number, documentNo: string) => {
    setError('');
    setMessage('');
    try {
      await postStoreSale(id);
      setMessage(`${documentNo} satışı tamamlandı.`);
      close();
      await load();
    } catch (reason) {
      const text = errorText(reason);
      if (editor !== null) setFormError(text);
      else setError(text);
    }
  };

  const remove = async (id: number, documentNo: string) => {
    if (!window.confirm(`${documentNo} taslak satışı silmek istiyor musunuz?`)) return;
    setError('');
    setMessage('');
    try {
      await deleteStoreSale(id);
      setMessage(`${documentNo} silindi.`);
      close();
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const columns: ErpListColumn<StoreSaleListItem>[] = [
    {
      key: 'documentNo',
      label: 'Belge No',
      locked: true,
      render: row => <span className="tasko-code-link">{row.documentNo}</span>,
      sortValue: row => row.documentNo,
      filter: { type: 'text', value: row => row.documentNo },
    },
    {
      key: 'date',
      label: 'Tarih',
      render: row => new Date(row.documentDate).toLocaleDateString('tr-TR'),
      sortValue: row => row.documentDate,
    },
    {
      key: 'customer',
      label: 'Müşteri',
      render: row => row.customerName,
      sortValue: row => row.customerName,
      filter: { type: 'text', value: row => row.customerName },
    },
    {
      key: 'warehouse',
      label: 'Depo',
      defaultHidden: true,
      render: row => row.warehouseName,
      sortValue: row => row.warehouseName,
    },
    { key: 'lines', label: 'Satır', align: 'end', render: row => row.lineCount, sortValue: row => row.lineCount },
    { key: 'total', label: 'Tutar', align: 'end', render: row => money(row.total), sortValue: row => row.total },
    { key: 'vat', label: 'KDV', align: 'end', defaultHidden: true, render: row => money(row.vatTotal), sortValue: row => row.vatTotal },
    { key: 'cash', label: 'Nakit', align: 'end', render: row => money(row.cashAmount), sortValue: row => row.cashAmount },
    { key: 'card', label: 'Kart', align: 'end', render: row => money(row.cardAmount), sortValue: row => row.cardAmount },
    { key: 'credit', label: 'Veresiye', align: 'end', render: row => money(row.creditAmount), sortValue: row => row.creditAmount },
    {
      key: 'status',
      label: 'Durum',
      render: row => (
        <CBadge color={row.status === 'Posted' ? 'success' : 'warning'}>{row.status === 'Posted' ? 'Tamamlandı' : 'Taslak'}</CBadge>
      ),
      sortValue: row => row.status,
      filter: {
        type: 'select',
        options: [{ value: 'Draft', label: 'Taslak' }, { value: 'Posted', label: 'Tamamlandı' }],
        value: row => row.status,
      },
    },
  ];

  const visibleRows = rows.filter(row => matches(row, search.trim()));
  const showList = editor === null || formDisplayMode === 'drawer';

  const extraActions: ErpFormExtraAction[] = [];
  if (editor && !readOnly) {
    extraActions.push({ key: 'draft', label: 'Taslak Kaydet', icon: <Save size={14} aria-hidden="true" />, onClick: () => save(false) });
  }
  if (editor && editor !== 'new' && !editor.posted) {
    extraActions.push({
      key: 'delete',
      label: 'Taslağı Sil',
      icon: <Trash2 size={14} aria-hidden="true" />,
      danger: true,
      onClick: () => remove(editor.id, editor.documentNo),
    });
  }

  const accountOptions = (method: StoreSalePaymentMethod) =>
    method === 'Cash' ? form.cashAccounts : method === 'Card' ? form.bankAccounts : [];

  const title = editor === 'new' ? 'Yeni Satış' : editor ? `Satış ${editor.documentNo}` : 'Mağaza Satışı';

  const summary = (
    <div id="store-sale-summary" className="d-flex flex-wrap gap-4 small">
      <span>Toplam: <strong>{money(total)} TL</strong></span>
      <span>İçindeki KDV: <strong>{money(vatTotal)}</strong></span>
      <span>Ödenen: <strong>{money(paid)}</strong></span>
      <span className={remaining === 0 ? 'text-success' : 'text-danger'}>Kalan: <strong>{money(remaining)}</strong></span>
    </div>
  );

  return (
    <>
      {showList && (
        <ErpListView
          storageKey="store-sales"
          tableId="store-sale-list"
          searchId="store-sale-search"
          icon={null}
          title="Mağaza Satışı"
          subtitle="Barkodla satış; nakit kasaya, kart bankaya, veresiye müşteri carisine işlenir"
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Belge no, müşteri veya depo ara..."
          onSearchChange={setSearch}
          activeFilters={[]}
          onResetFilters={() => setSearch('')}
          headerActions={(
            <CButton id="store-sale-new" type="button" size="sm" color="primary" onClick={openNew}>
              <Plus size={14} aria-hidden="true" />
              <span>Yeni Satış</span>
            </CButton>
          )}
          columns={columns}
          rows={visibleRows}
          rowKey={row => row.id}
          exportFileName="magaza-satislari"
          emptyText="Mağaza satışı bulunamadı."
          rowActions={row => (row.status === 'Posted'
            ? [{ key: 'inspect', label: 'İncele', icon: <Eye size={14} aria-hidden="true" />, onClick: () => openExisting(row) }]
            : [
                { key: 'edit', label: 'Değiştir', icon: <Pencil size={14} aria-hidden="true" />, onClick: () => openExisting(row) },
                { key: 'post', label: 'Satışı Tamamla', icon: <CheckCircle2 size={14} aria-hidden="true" />, onClick: () => post(row.id, row.documentNo) },
                { key: 'delete', label: 'Sil', icon: <Trash2 size={14} aria-hidden="true" />, danger: true, onClick: () => remove(row.id, row.documentNo) },
              ])}
        />
      )}

      <ErpFormShell
        visible={editor !== null}
        breadcrumb={['Satış Kanalları', 'Mağaza', 'Mağaza Satışı']}
        title={title}
        subtitle="Barkod okutun; aynı ürün tekrar okutulursa miktar artar. Ödemeler Detay Bilgiler sekmesinde."
        codeBadge={editor && editor !== 'new' ? editor.documentNo : undefined}
        statusBadge={editor && editor !== 'new'
          ? { tone: editor.posted ? 'success' : 'warning', label: editor.posted ? 'Tamamlandı' : 'Taslak' }
          : undefined}
        summaryStrip={summary}
        formId="store-sale-form"
        saveButtonId="store-sale-complete"
        saveLabel="Satışı Tamamla"
        activeTab={tab}
        onTabChange={setTab}
        onClose={close}
        onSubmit={submit}
        error={formError}
        message={formMessage}
        saving={saving}
        readOnly={readOnly}
        extraActions={extraActions}
        generalTab={(
          <div className="d-flex flex-column gap-3">
            <CRow className="g-3">
              <CCol md={6}>
                <CFormLabel htmlFor="store-sale-date">Tarih</CFormLabel>
                <CFormInput
                  id="store-sale-date"
                  type="date"
                  size="sm"
                  required
                  disabled={readOnly}
                  value={draft.documentDate}
                  onChange={event => setDraft(current => ({ ...current, documentDate: event.target.value }))}
                />
              </CCol>
              <CCol md={6}>
                <CFormLabel htmlFor="store-sale-warehouse">Depo</CFormLabel>
                <CFormSelect
                  id="store-sale-warehouse"
                  size="sm"
                  disabled={readOnly}
                  value={draft.warehouseId ?? ''}
                  onChange={event => setDraft(current => ({ ...current, warehouseId: event.target.value === '' ? null : Number(event.target.value) }))}
                >
                  <option value="">Seçiniz</option>
                  {form.warehouses.map(option => <option key={option.id} value={option.id}>{option.name}</option>)}
                </CFormSelect>
              </CCol>
              <CCol md={12}>
                <CFormLabel htmlFor="store-sale-customer">Müşteri</CFormLabel>
                <CFormSelect
                  id="store-sale-customer"
                  size="sm"
                  disabled={readOnly}
                  value={draft.customerId ?? ''}
                  onChange={event => setDraft(current => ({ ...current, customerId: event.target.value === '' ? null : Number(event.target.value) }))}
                >
                  <option value="">Perakende Müşteri</option>
                  {form.customers.map(option => <option key={option.id} value={option.id}>{option.code} — {option.name}</option>)}
                </CFormSelect>
                <div className="form-text">Veresiye satış için müşteri seçin.</div>
              </CCol>
            </CRow>

            {!readOnly && (
              <div>
                <CFormLabel htmlFor="store-sale-scan">Barkod / Ürün</CFormLabel>
                <div className="d-flex gap-2">
                  <CFormInput
                    id="store-sale-scan"
                    ref={scanRef}
                    size="sm"
                    autoComplete="off"
                    placeholder="Barkod okutun veya kod / ad yazıp Enter'a basın"
                    value={scan}
                    onChange={event => setScan(event.target.value)}
                    onKeyDown={onScanKey}
                  />
                  <CButton id="store-sale-scan-add" type="button" size="sm" color="light" className="tasko-btn-outline" onClick={runScan}>
                    <ScanBarcode size={14} aria-hidden="true" />
                    <span>Ekle</span>
                  </CButton>
                </div>
                {results.length > 0 && (
                  <div id="store-sale-results" className="list-group mt-2">
                    {results.map(item => (
                      <button
                        key={item.stockCardId}
                        type="button"
                        className="list-group-item list-group-item-action d-flex justify-content-between small"
                        onClick={() => addItem(item)}
                      >
                        <span>{item.code} — {item.name}{item.isService ? ' (hizmet)' : ''}</span>
                        <span>
                          {money(item.unitPrice)} TL
                          {item.available !== null && item.available !== undefined && <span className="text-body-secondary ms-2">Stok: {item.available}</span>}
                        </span>
                      </button>
                    ))}
                  </div>
                )}
              </div>
            )}

            <div className="table-responsive">
              <CTable id="store-sale-lines" small className="align-middle mb-0">
                <thead>
                  <tr>
                    <th style={{ minWidth: 220 }}>Ürün / Hizmet</th>
                    <th className="text-end" style={{ minWidth: 90 }}>Miktar</th>
                    <th className="text-end" style={{ minWidth: 120 }}>Fiyat (KDV dahil)</th>
                    <th className="text-end" style={{ minWidth: 70 }}>KDV %</th>
                    <th className="text-end" style={{ minWidth: 110 }}>Tutar</th>
                    {!readOnly && <th style={{ width: 40 }} />}
                  </tr>
                </thead>
                <tbody>
                  {draft.lines.length === 0 && (
                    <tr><td colSpan={readOnly ? 5 : 6} className="text-body-secondary small">Henüz satır yok.</td></tr>
                  )}
                  {draft.lines.map(line => {
                    const short = !line.isService && line.available !== null && num(line.quantity) > line.available;
                    return (
                      <tr key={line.key}>
                        <td>
                          <div>{line.code} — {line.name}</div>
                          <div className="small text-body-secondary">
                            {line.isService ? 'Hizmet (stok düşmez)' : `${line.unitCode}${line.available !== null ? ` · Stok: ${line.available}` : ''}`}
                            {short && <span className="text-danger ms-2">Stok yetersiz</span>}
                          </div>
                        </td>
                        <td>
                          <CFormInput
                            size="sm"
                            type="number"
                            min="0"
                            step="1"
                            className="text-end"
                            aria-label="Miktar"
                            disabled={readOnly}
                            value={line.quantity}
                            onChange={event => patchLine(line.key, { quantity: event.target.value })}
                          />
                        </td>
                        <td>
                          <CFormInput
                            size="sm"
                            type="number"
                            min="0"
                            step="0.01"
                            className="text-end"
                            aria-label="Fiyat"
                            disabled={readOnly}
                            value={line.unitPrice}
                            onChange={event => patchLine(line.key, { unitPrice: event.target.value })}
                          />
                        </td>
                        <td className="text-end">%{line.vatRate}</td>
                        <td className="text-end">{money(lineTotal(line))}</td>
                        {!readOnly && (
                          <td>
                            <CButton
                              type="button"
                              size="sm"
                              color="light"
                              aria-label="Satırı sil"
                              onClick={() => setDraft(current => ({ ...current, lines: current.lines.filter(item => item.key !== line.key) }))}
                            >
                              <Trash2 size={14} aria-hidden="true" />
                            </CButton>
                          </td>
                        )}
                      </tr>
                    );
                  })}
                </tbody>
              </CTable>
            </div>
          </div>
        )}
        detailTab={(
          <div className="d-flex flex-column gap-3">
            <div>
              <div className="tasko-form-section-title mb-2">Ödemeler</div>
              {!readOnly && (
                <div className="d-flex flex-wrap gap-2 mb-2">
                  <CButton id="store-sale-pay-cash" type="button" size="sm" color="light" className="tasko-btn-outline" disabled={remaining <= 0} onClick={() => payRemaining('Cash')}>
                    <Banknote size={14} aria-hidden="true" />
                    <span>Kalanı Nakit</span>
                  </CButton>
                  <CButton id="store-sale-pay-card" type="button" size="sm" color="light" className="tasko-btn-outline" disabled={remaining <= 0} onClick={() => payRemaining('Card')}>
                    <CreditCard size={14} aria-hidden="true" />
                    <span>Kalanı Kart</span>
                  </CButton>
                  <CButton
                    id="store-sale-pay-credit"
                    type="button"
                    size="sm"
                    color="light"
                    className="tasko-btn-outline"
                    disabled={remaining <= 0 || !draft.customerId}
                    title={draft.customerId ? undefined : 'Veresiye için Genel Bilgiler sekmesinde müşteri seçin.'}
                    onClick={() => payRemaining('Credit')}
                  >
                    <span>Kalanı Veresiye</span>
                  </CButton>
                </div>
              )}
              <div className="table-responsive">
                <CTable id="store-sale-payments" small className="align-middle mb-0">
                  <thead>
                    <tr>
                      <th style={{ minWidth: 120 }}>Ödeme</th>
                      <th style={{ minWidth: 200 }}>Kasa / Banka</th>
                      <th className="text-end" style={{ minWidth: 120 }}>Tutar</th>
                      {!readOnly && <th style={{ width: 40 }} />}
                    </tr>
                  </thead>
                  <tbody>
                    {draft.payments.length === 0 && (
                      <tr><td colSpan={readOnly ? 3 : 4} className="text-body-secondary small">Ödeme girilmedi.</td></tr>
                    )}
                    {draft.payments.map(payment => (
                      <tr key={payment.key}>
                        <td>
                          <CFormSelect
                            size="sm"
                            aria-label="Ödeme tipi"
                            disabled={readOnly}
                            value={payment.method}
                            onChange={event => {
                              const method = event.target.value as StoreSalePaymentMethod;
                              patchPayment(payment.key, { method, accountId: defaultAccount(method) });
                            }}
                          >
                            {(Object.keys(methodLabels) as StoreSalePaymentMethod[]).map(method => (
                              <option key={method} value={method}>{methodLabels[method]}</option>
                            ))}
                          </CFormSelect>
                        </td>
                        <td>
                          {payment.method === 'Credit' ? (
                            <span className="small text-body-secondary">Müşteri carisine yazılır</span>
                          ) : (
                            <CFormSelect
                              size="sm"
                              aria-label="Kasa veya banka"
                              disabled={readOnly}
                              value={payment.accountId ?? ''}
                              onChange={event => patchPayment(payment.key, { accountId: event.target.value === '' ? null : Number(event.target.value) })}
                            >
                              <option value="">Seçiniz</option>
                              {accountOptions(payment.method).map(option => <option key={option.id} value={option.id}>{option.code} — {option.name}</option>)}
                            </CFormSelect>
                          )}
                        </td>
                        <td>
                          <CFormInput
                            size="sm"
                            type="number"
                            min="0"
                            step="0.01"
                            className="text-end"
                            aria-label="Ödeme tutarı"
                            disabled={readOnly}
                            value={payment.amount}
                            onChange={event => patchPayment(payment.key, { amount: event.target.value })}
                          />
                        </td>
                        {!readOnly && (
                          <td>
                            <CButton
                              type="button"
                              size="sm"
                              color="light"
                              aria-label="Ödemeyi sil"
                              onClick={() => setDraft(current => ({ ...current, payments: current.payments.filter(item => item.key !== payment.key) }))}
                            >
                              <Trash2 size={14} aria-hidden="true" />
                            </CButton>
                          </td>
                        )}
                      </tr>
                    ))}
                  </tbody>
                </CTable>
              </div>
              {form.cashAccounts.length === 0 && (
                <div className="form-text">Aktif nakit kasa yok; nakit ödeme için önce kasa kartı tanımlayın.</div>
              )}
            </div>
            <div>
              <CFormLabel htmlFor="store-sale-description">Açıklama</CFormLabel>
              <CFormTextarea
                id="store-sale-description"
                rows={2}
                maxLength={500}
                disabled={readOnly}
                value={draft.description}
                onChange={event => setDraft(current => ({ ...current, description: event.target.value }))}
              />
            </div>
            {editor && editor !== 'new' && editor.collections.length > 0 && (
              <p id="store-sale-collections" className="small mb-0">
                Otomatik tahsilat fişleri: <strong>{editor.collections.join(', ')}</strong> (Finans Fişleri ekranında görünür).
              </p>
            )}
            <p className="small text-body-secondary mb-0">
              "Satışı Tamamla" stoğu düşer; nakit kasaya Tahsilat Makbuzu, kart bankaya Gelen Havale olarak işlenir; veresiye müşteri carisinde açık kalır.
              Taslak hiçbir bakiyeyi değiştirmez. Tamamlanan satış değiştirilemez ve silinemez.
            </p>
          </div>
        )}
      />
    </>
  );
}
