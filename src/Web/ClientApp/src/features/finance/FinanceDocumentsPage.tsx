import { useEffect, useMemo, useState, type FormEvent } from 'react';
import { useSearchParams } from 'react-router-dom';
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
import { CheckCircle2, Eye, FileSpreadsheet, Pencil, Plus, Trash2 } from 'lucide-react';
import { FinanceImportModal } from './components/FinanceImportModal';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import {
  type ErpActiveFilterChip,
  type ErpFormExtraAction,
  ErpFormShell,
  type ErpListColumn,
  ErpListView,
} from '../../shared/components/coreui';
import { errorText } from '../../shared/api/httpClient';
import type { FinanceAccountKind, FinanceDocumentType, FinanceSide } from '../../shared/api/enums';
import {
  type FinanceDocumentDetail,
  type FinanceDocumentInput,
  type FinanceDocumentLineInput,
  type FinanceDocumentListItem,
  createFinanceDocument,
  deleteFinanceDocument,
  getFinanceDocument,
  listBankAccounts,
  listCashAccounts,
  listExpenseCards,
  listFinanceDocuments,
  listParties,
  postFinanceDocument,
  updateFinanceDocument,
} from './api/financeApi';

/** Backend `FinancePostingRules` ile aynı: başlık kartı ve tarafı, detay kartları, denklik. */
type TypeRule = {
  headerKinds: FinanceAccountKind[];
  headerSide: FinanceSide | null;
  detailKinds: FinanceAccountKind[];
  requiresBalance: boolean;
  hint: string;
};

const typeOrder: FinanceDocumentType[] = [
  'Collection',
  'Payment',
  'IncomingTransfer',
  'OutgoingTransfer',
  'Virement',
  'Opening',
  'Expense',
  'ExpenseRefund',
];

/** Masraf kartlı fişler: detayda masraf kartı ve bilgi amaçlı KDV. */
const isExpenseType = (type: FinanceDocumentType) => type === 'Expense' || type === 'ExpenseRefund';

const typeLabels: Record<FinanceDocumentType, string> = {
  Collection: 'Tahsilat Makbuzu',
  Payment: 'Tediye Makbuzu',
  IncomingTransfer: 'Gelen Havale',
  OutgoingTransfer: 'Gönderilen Havale',
  Virement: 'Virman',
  Opening: 'Cari Devir',
  Expense: 'Masraf Fişi',
  ExpenseRefund: 'Masraf İadesi',
};

const rules: Record<FinanceDocumentType, TypeRule> = {
  Collection: {
    headerKinds: ['Cash'], headerSide: 'Debit', detailKinds: ['Customer', 'Supplier'], requiresBalance: true,
    hint: 'Kasaya giren para: kasa borç, müşteri/tedarikçi alacak.',
  },
  Payment: {
    headerKinds: ['Cash'], headerSide: 'Credit', detailKinds: ['Customer', 'Supplier'], requiresBalance: true,
    hint: 'Kasadan çıkan para: kasa alacak, müşteri/tedarikçi borç.',
  },
  IncomingTransfer: {
    headerKinds: ['Bank'], headerSide: 'Debit', detailKinds: ['Customer', 'Supplier'], requiresBalance: true,
    hint: 'Bankaya gelen havale/EFT veya kartla tahsilat: banka borç, cari alacak.',
  },
  OutgoingTransfer: {
    headerKinds: ['Bank'], headerSide: 'Credit', detailKinds: ['Customer', 'Supplier'], requiresBalance: true,
    hint: 'Bankadan gönderilen havale/EFT: banka alacak, cari borç.',
  },
  Virement: {
    headerKinds: [], headerSide: null, detailKinds: ['Cash', 'Bank', 'Customer', 'Supplier'], requiresBalance: true,
    hint: 'Kasa, banka ve cari hesaplar arasında aktarım; borç toplamı alacak toplamına eşit olmalı.',
  },
  Opening: {
    headerKinds: [], headerSide: null, detailKinds: ['Customer', 'Supplier', 'Cash', 'Bank'], requiresBalance: false,
    hint: 'Açılış bakiyeleri: müşteri borcu borç, tedarikçi borcumuz alacak, kasa/banka mevcudu borç tarafına yazılır. Denklik aranmaz.',
  },
  Expense: {
    headerKinds: ['Cash', 'Bank', 'Supplier'], headerSide: 'Credit', detailKinds: ['Expense'], requiresBalance: true,
    hint: 'Gider ödemesi: kasa, banka veya tedarikçi alacak; masraf kartı borç. Tutar KDV dahildir, KDV bilgi amaçlı ayrılır.',
  },
  ExpenseRefund: {
    headerKinds: ['Cash', 'Bank', 'Supplier', 'Customer'], headerSide: 'Debit', detailKinds: ['Expense'], requiresBalance: true,
    hint: 'Geri gelen gider (ör. pazaryerinin iade ettiği komisyon): kasa, banka, tedarikçi veya müşteri borç; masraf kartı alacak.',
  },
};

const kindLabels: Record<FinanceAccountKind, string> = {
  Customer: 'Müşteri',
  Supplier: 'Tedarikçi',
  Cash: 'Kasa',
  Bank: 'Banka',
  Expense: 'Masraf',
};

type Option = { id: number; label: string; vatRate?: number };
type Lookups = Record<FinanceAccountKind, Option[]>;

const emptyLookups: Lookups = { Customer: [], Supplier: [], Cash: [], Bank: [], Expense: [] };

type LineDraft = {
  key: string;
  accountKind: FinanceAccountKind;
  accountId: number | null;
  /** Başlıklı tiplerde tek tutar; taraf kuraldan gelir. */
  amount: string;
  /** Başlıksız tiplerde (virman, cari devir) borç veya alacaktan biri. */
  debit: string;
  credit: string;
  vatRate: string;
  note: string;
};

type Draft = {
  documentType: FinanceDocumentType;
  documentDate: string;
  description: string;
  headerKind: FinanceAccountKind;
  headerAccountId: number | null;
  lines: LineDraft[];
};

type Editor = 'new' | { id: number; documentNo: string; posted: boolean };

let lineSeed = 0;
const nextKey = () => `line-${++lineSeed}`;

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

function blankLine(kind: FinanceAccountKind, vatRate = ''): LineDraft {
  return { key: nextKey(), accountKind: kind, accountId: null, amount: '', debit: '', credit: '', vatRate, note: '' };
}

function blankDraft(type: FinanceDocumentType): Draft {
  const rule = rules[type];
  return {
    documentType: type,
    documentDate: today(),
    description: '',
    headerKind: rule.headerKinds[0] ?? 'Cash',
    headerAccountId: null,
    lines: [blankLine(rule.detailKinds[0], isExpenseType(type) ? '20' : '')],
  };
}

function fromDetail(detail: FinanceDocumentDetail): Draft {
  const header = detail.lines.find(line => line.isHeader);
  const rule = rules[detail.documentType];
  return {
    documentType: detail.documentType,
    documentDate: detail.documentDate,
    description: detail.description ?? '',
    headerKind: header?.accountKind ?? rule.headerKinds[0] ?? 'Cash',
    headerAccountId: header?.accountId ?? null,
    lines: detail.lines
      .filter(line => !line.isHeader)
      .map(line => ({
        key: nextKey(),
        accountKind: line.accountKind,
        accountId: line.accountId,
        amount: String(line.debit || line.credit),
        debit: line.debit ? String(line.debit) : '',
        credit: line.credit ? String(line.credit) : '',
        vatRate: line.vatRate === null ? '' : String(line.vatRate),
        note: line.note ?? '',
      })),
  };
}

function toInput(draft: Draft): FinanceDocumentInput {
  const rule = rules[draft.documentType];
  const lines: FinanceDocumentLineInput[] = [];
  if (rule.headerSide) {
    const detailSide: FinanceSide = rule.headerSide === 'Debit' ? 'Credit' : 'Debit';
    const total = draft.lines.reduce((sum, line) => sum + num(line.amount), 0);
    lines.push({
      accountKind: draft.headerKind,
      accountId: draft.headerAccountId ?? 0,
      side: rule.headerSide,
      amount: Math.round(total * 100) / 100,
      isHeader: true,
      note: null,
      vatRate: null,
    });
    for (const line of draft.lines) {
      lines.push({
        accountKind: line.accountKind,
        accountId: line.accountId ?? 0,
        side: detailSide,
        amount: num(line.amount),
        isHeader: false,
        note: line.note.trim() || null,
        vatRate: line.accountKind === 'Expense' && line.vatRate !== '' ? num(line.vatRate) : null,
      });
    }
  } else {
    for (const line of draft.lines) {
      const debit = num(line.debit);
      lines.push({
        accountKind: line.accountKind,
        accountId: line.accountId ?? 0,
        side: debit > 0 ? 'Debit' : 'Credit',
        amount: debit > 0 ? debit : num(line.credit),
        isHeader: false,
        note: line.note.trim() || null,
        vatRate: null,
      });
    }
  }

  return {
    documentType: draft.documentType,
    documentDate: draft.documentDate,
    description: draft.description.trim() || null,
    lines,
  };
}

function totals(draft: Draft) {
  const rule = rules[draft.documentType];
  if (rule.headerSide) {
    const total = draft.lines.reduce((sum, line) => sum + num(line.amount), 0);
    return { debit: total, credit: total };
  }

  return {
    debit: draft.lines.reduce((sum, line) => sum + num(line.debit), 0),
    credit: draft.lines.reduce((sum, line) => sum + num(line.credit), 0),
  };
}

function matches(row: FinanceDocumentListItem, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.documentNo, typeLabels[row.documentType], row.headerAccountName ?? '', row.description ?? '']
    .some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

export function FinanceDocumentsPage() {
  const { formDisplayMode } = useUiPreferences();
  const [searchParams, setSearchParams] = useSearchParams();
  const [rows, setRows] = useState<FinanceDocumentListItem[]>([]);
  const [lookups, setLookups] = useState<Lookups>(emptyLookups);
  const [search, setSearch] = useState('');
  const [typeFilter, setTypeFilter] = useState<FinanceDocumentType | ''>('');
  const [editor, setEditor] = useState<Editor | null>(null);
  const [draft, setDraft] = useState<Draft>(blankDraft('Collection'));
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const [importOpen, setImportOpen] = useState(false);
  const load = () => listFinanceDocuments().then(setRows).catch(reason => setError(errorText(reason)));

  const loadLookups = async () => {
    const [customers, suppliers, cash, banks, expenses] = await Promise.all([
      listParties('Customers'),
      listParties('Suppliers'),
      listCashAccounts(),
      listBankAccounts(),
      listExpenseCards(),
    ]);
    const next: Lookups = {
      // Pasif cari de listelenir: açık bakiyesi tahsil edilebilir / ödenebilir.
      Customer: customers.map(item => ({ id: item.id, label: `${item.code} — ${item.name}${item.isActive ? '' : ' (pasif)'}` })),
      Supplier: suppliers.map(item => ({ id: item.id, label: `${item.code} — ${item.name}${item.isActive ? '' : ' (pasif)'}` })),
      Cash: cash.filter(item => item.isActive).map(item => ({ id: item.id, label: `${item.code} — ${item.name}` })),
      Bank: banks.filter(item => item.isActive).map(item => ({ id: item.id, label: `${item.code} — ${item.name}` })),
      Expense: expenses.filter(item => item.isActive).map(item => ({
        id: item.id, label: `${item.code} — ${item.name}`, vatRate: item.purchaseVatRate,
      })),
    };
    setLookups(next);
    return next;
  };

  useEffect(() => {
    load();
    loadLookups().catch(reason => setError(errorText(reason)));
  }, []);

  /** Cari kart kısayolu: ?yeni=Collection&musteri=12 veya ?yeni=Payment&tedarikci=7. */
  useEffect(() => {
    const type = searchParams.get('yeni') as FinanceDocumentType | null;
    if (!type || !typeOrder.includes(type)) return;
    const customer = Number(searchParams.get('musteri'));
    const supplier = Number(searchParams.get('tedarikci'));
    const next = blankDraft(type);
    if (customer > 0 && rules[type].detailKinds.includes('Customer')) {
      next.lines = [{ ...blankLine('Customer'), accountId: customer }];
    } else if (supplier > 0 && rules[type].detailKinds.includes('Supplier')) {
      next.lines = [{ ...blankLine('Supplier'), accountId: supplier }];
    }
    setDraft(next);
    setFormError('');
    setMessage('');
    setEditor('new');
    setSearchParams({}, { replace: true });
  }, [searchParams, setSearchParams]);

  const rule = rules[draft.documentType];
  const readOnly = editor !== null && editor !== 'new' && editor.posted;
  const sum = totals(draft);
  const difference = Math.round((sum.debit - sum.credit) * 100) / 100;

  const openNew = () => {
    setDraft(blankDraft(typeFilter || 'Collection'));
    setFormError('');
    setMessage('');
    setEditor('new');
  };

  const openExisting = async (row: FinanceDocumentListItem) => {
    setError('');
    setMessage('');
    setFormError('');
    try {
      const detail = await getFinanceDocument(row.id);
      setDraft(fromDetail(detail));
      setEditor({ id: detail.id, documentNo: detail.documentNo, posted: detail.status === 'Posted' });
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const close = () => {
    setEditor(null);
    setFormError('');
  };

  const changeType = (type: FinanceDocumentType) => {
    setDraft(current => ({ ...blankDraft(type), documentDate: current.documentDate, description: current.description }));
  };

  const patchLine = (key: string, patch: Partial<LineDraft>) => {
    setDraft(current => ({
      ...current,
      lines: current.lines.map(line => (line.key === key ? { ...line, ...patch } : line)),
    }));
  };

  const pickAccount = (line: LineDraft, value: string) => {
    const id = value === '' ? null : Number(value);
    const option = lookups[line.accountKind].find(item => item.id === id);
    patchLine(line.key, {
      accountId: id,
      vatRate: line.accountKind === 'Expense' && option?.vatRate !== undefined ? String(option.vatRate) : line.vatRate,
    });
  };

  const validate = (): string => {
    if (rule.headerSide && !draft.headerAccountId) return `${kindLabels[draft.headerKind]} seçilmeli.`;
    if (draft.lines.length === 0) return 'En az bir satır girin.';
    if (draft.lines.some(line => !line.accountId)) return 'Her satırda kart seçilmeli.';
    if (rule.headerSide) {
      if (draft.lines.some(line => num(line.amount) <= 0)) return 'Satır tutarı sıfırdan büyük olmalı.';
    } else {
      if (draft.lines.some(line => (num(line.debit) > 0) === (num(line.credit) > 0))) {
        return 'Her satırda borç veya alacaktan yalnız biri girilmeli.';
      }
      if (rule.requiresBalance && difference !== 0) return `Fiş dengeli değil: fark ${money(difference)} TL.`;
    }
    return '';
  };

  const save = async (event: FormEvent) => {
    event.preventDefault();
    if (!editor || readOnly) return;
    const problem = validate();
    if (problem) {
      setFormError(problem);
      return;
    }
    setSaving(true);
    setFormError('');
    try {
      if (editor === 'new') {
        await createFinanceDocument(toInput(draft));
        setMessage(`${typeLabels[draft.documentType]} taslak olarak kaydedildi. İşlemek için satır menüsünden "İşle"yi seçin.`);
      } else {
        await updateFinanceDocument(editor.id, toInput(draft));
        setMessage(`${editor.documentNo} güncellendi.`);
      }
      close();
      await load();
    } catch (reason) {
      setFormError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const post = async (id: number, documentNo: string) => {
    setError('');
    setMessage('');
    try {
      await postFinanceDocument(id);
      setMessage(`${documentNo} işlendi.`);
      close();
      await load();
    } catch (reason) {
      const text = errorText(reason);
      if (editor !== null) setFormError(text);
      else setError(text);
    }
  };

  const remove = async (id: number, documentNo: string) => {
    if (!window.confirm(`${documentNo} taslak fişini silmek istiyor musunuz?`)) return;
    setError('');
    setMessage('');
    try {
      await deleteFinanceDocument(id);
      setMessage(`${documentNo} silindi.`);
      close();
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const columns: ErpListColumn<FinanceDocumentListItem>[] = [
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
      key: 'type',
      label: 'Fiş Tipi',
      render: row => typeLabels[row.documentType],
      sortValue: row => typeLabels[row.documentType],
      filter: {
        type: 'select',
        options: typeOrder.map(type => ({ value: type, label: typeLabels[type] })),
        value: row => row.documentType,
      },
    },
    {
      key: 'header',
      label: 'Kasa / Banka',
      render: row => row.headerAccountName ?? '—',
      sortValue: row => row.headerAccountName ?? '',
      filter: { type: 'text', value: row => row.headerAccountName },
    },
    {
      key: 'description',
      label: 'Açıklama',
      defaultHidden: true,
      render: row => row.description ?? '',
      sortValue: row => row.description ?? '',
    },
    {
      key: 'debit',
      label: 'Borç',
      align: 'end',
      render: row => money(row.totalDebit),
      sortValue: row => row.totalDebit,
    },
    {
      key: 'credit',
      label: 'Alacak',
      align: 'end',
      render: row => money(row.totalCredit),
      sortValue: row => row.totalCredit,
    },
    {
      key: 'status',
      label: 'Durum',
      render: row => (
        <CBadge color={row.status === 'Posted' ? 'success' : 'warning'}>{row.status === 'Posted' ? 'İşlendi' : 'Taslak'}</CBadge>
      ),
      sortValue: row => row.status,
      filter: {
        type: 'select',
        options: [{ value: 'Draft', label: 'Taslak' }, { value: 'Posted', label: 'İşlendi' }],
        value: row => row.status,
      },
    },
  ];

  const visibleRows = rows.filter(row => (!typeFilter || row.documentType === typeFilter) && matches(row, search.trim()));
  const showList = editor === null || formDisplayMode === 'drawer';

  const activeFilters: ErpActiveFilterChip[] = typeFilter
    ? [{ key: 'type', label: `Fiş Tipi: ${typeLabels[typeFilter]}`, onRemove: () => setTypeFilter('') }]
    : [];

  const extraActions: ErpFormExtraAction[] = editor && editor !== 'new' && !editor.posted
    ? [
        {
          key: 'post',
          label: 'İşle',
          icon: <CheckCircle2 size={14} aria-hidden="true" />,
          onClick: () => post(editor.id, editor.documentNo),
        },
        {
          key: 'delete',
          label: 'Taslağı Sil',
          icon: <Trash2 size={14} aria-hidden="true" />,
          danger: true,
          onClick: () => remove(editor.id, editor.documentNo),
        },
      ]
    : [];

  const headerOptions = useMemo(() => lookups[draft.headerKind], [lookups, draft.headerKind]);
  const detailSideLabel = rule.headerSide === 'Debit' ? 'Alacak' : 'Borç';
  const vatTotal = draft.lines
    .filter(line => line.accountKind === 'Expense' && line.vatRate !== '')
    .reduce((total, line) => {
      const rate = num(line.vatRate);
      return total + Math.round((num(line.amount) * rate / (100 + rate)) * 100) / 100;
    }, 0);

  const title = editor === 'new'
    ? `Yeni ${typeLabels[draft.documentType]}`
    : editor ? `${typeLabels[draft.documentType]} ${editor.documentNo}` : 'Finans Fişi';

  return (
    <>
      {showList && (
        <ErpListView
          storageKey="finance-documents"
          tableId="finance-document-list"
          searchId="finance-document-search"
          icon={null}
          title="Finans Fişleri"
          subtitle="Tahsilat, tediye, havale, virman, cari devir ve masraf fişleri; işlenen fiş kasa, banka ve cariye yazılır"
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Belge no, fiş tipi, kasa/banka veya açıklama ara..."
          onSearchChange={setSearch}
          activeFilters={activeFilters}
          onResetFilters={() => setTypeFilter('')}
          drawerFilters={(
            <div>
              <CFormLabel htmlFor="finance-document-type-filter">Fiş Tipi</CFormLabel>
              <CFormSelect
                id="finance-document-type-filter"
                size="sm"
                value={typeFilter}
                onChange={event => setTypeFilter(event.target.value as FinanceDocumentType | '')}
              >
                <option value="">Tümü</option>
                {typeOrder.map(type => <option key={type} value={type}>{typeLabels[type]}</option>)}
              </CFormSelect>
            </div>
          )}
          headerActions={(
            <>
              <CButton id="finance-document-import" type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setImportOpen(true)}>
                <FileSpreadsheet size={14} aria-hidden="true" />
                <span>Excel'den Aktar</span>
              </CButton>
              <CButton id="finance-document-new" type="button" size="sm" color="primary" onClick={openNew}>
                <Plus size={14} aria-hidden="true" />
                <span>Yeni Fiş</span>
              </CButton>
            </>
          )}
          columns={columns}
          rows={visibleRows}
          rowKey={row => row.id}
          exportFileName="finans-fisleri"
          emptyText="Finans fişi bulunamadı."
          rowActions={row => (row.status === 'Posted'
            ? [{ key: 'inspect', label: 'İncele', icon: <Eye size={14} aria-hidden="true" />, onClick: () => openExisting(row) }]
            : [
                { key: 'edit', label: 'Değiştir', icon: <Pencil size={14} aria-hidden="true" />, onClick: () => openExisting(row) },
                { key: 'post', label: 'İşle', icon: <CheckCircle2 size={14} aria-hidden="true" />, onClick: () => post(row.id, row.documentNo) },
                { key: 'delete', label: 'Sil', icon: <Trash2 size={14} aria-hidden="true" />, danger: true, onClick: () => remove(row.id, row.documentNo) },
              ])}
        />
      )}

      <ErpFormShell
        visible={editor !== null}
        breadcrumb={['Finans Yönetimi', 'Finans Hareketleri', 'Finans Fişleri']}
        title={title}
        subtitle={rule.hint}
        codeBadge={editor && editor !== 'new' ? editor.documentNo : undefined}
        statusBadge={editor && editor !== 'new'
          ? { tone: editor.posted ? 'success' : 'warning', label: editor.posted ? 'İşlendi' : 'Taslak' }
          : undefined}
        formId="finance-document-form"
        saveButtonId="finance-document-save"
        onClose={close}
        onSubmit={save}
        error={formError}
        saving={saving}
        readOnly={readOnly}
        extraActions={extraActions}
        generalTab={(
          <div className="d-flex flex-column gap-3">
            <CRow className="g-3">
              <CCol md={6}>
                <CFormLabel htmlFor="finance-document-type">Fiş Tipi</CFormLabel>
                <CFormSelect
                  id="finance-document-type"
                  size="sm"
                  disabled={editor !== 'new'}
                  value={draft.documentType}
                  onChange={event => changeType(event.target.value as FinanceDocumentType)}
                >
                  {typeOrder.map(type => <option key={type} value={type}>{typeLabels[type]}</option>)}
                </CFormSelect>
              </CCol>
              <CCol md={6}>
                <CFormLabel htmlFor="finance-document-date">Tarih</CFormLabel>
                <CFormInput
                  id="finance-document-date"
                  type="date"
                  size="sm"
                  required
                  disabled={readOnly}
                  value={draft.documentDate}
                  onChange={event => setDraft(current => ({ ...current, documentDate: event.target.value }))}
                />
              </CCol>
              {rule.headerSide && rule.headerKinds.length > 1 && (
                <CCol md={6}>
                  <CFormLabel htmlFor="finance-document-header-kind">Ödeyen</CFormLabel>
                  <CFormSelect
                    id="finance-document-header-kind"
                    size="sm"
                    disabled={readOnly}
                    value={draft.headerKind}
                    onChange={event => setDraft(current => ({
                      ...current, headerKind: event.target.value as FinanceAccountKind, headerAccountId: null,
                    }))}
                  >
                    {rule.headerKinds.map(kind => <option key={kind} value={kind}>{kindLabels[kind]}</option>)}
                  </CFormSelect>
                </CCol>
              )}
              {rule.headerSide && (
                <CCol md={6}>
                  <CFormLabel htmlFor="finance-document-header-account">
                    {kindLabels[draft.headerKind]} ({rule.headerSide === 'Debit' ? 'borç' : 'alacak'})
                  </CFormLabel>
                  <CFormSelect
                    id="finance-document-header-account"
                    size="sm"
                    required
                    disabled={readOnly}
                    value={draft.headerAccountId ?? ''}
                    onChange={event => setDraft(current => ({
                      ...current, headerAccountId: event.target.value === '' ? null : Number(event.target.value),
                    }))}
                  >
                    <option value="">Seçiniz</option>
                    {headerOptions.map(option => <option key={option.id} value={option.id}>{option.label}</option>)}
                  </CFormSelect>
                  {headerOptions.length === 0 && (
                    <div className="form-text">Aktif {kindLabels[draft.headerKind].toLocaleLowerCase('tr-TR')} kartı yok; önce kartı tanımlayın.</div>
                  )}
                </CCol>
              )}
            </CRow>

            <div className="table-responsive">
              <CTable id="finance-document-lines" small className="align-middle mb-0">
                <thead>
                  <tr>
                    {rule.detailKinds.length > 1 && <th style={{ minWidth: 120 }}>Kart Türü</th>}
                    <th style={{ minWidth: 220 }}>Kart</th>
                    {rule.headerSide ? (
                      <th className="text-end" style={{ minWidth: 130 }}>Tutar ({detailSideLabel})</th>
                    ) : (
                      <>
                        <th className="text-end" style={{ minWidth: 120 }}>Borç</th>
                        <th className="text-end" style={{ minWidth: 120 }}>Alacak</th>
                      </>
                    )}
                    {isExpenseType(draft.documentType) && <th className="text-end" style={{ minWidth: 90 }}>KDV %</th>}
                    <th style={{ minWidth: 160 }}>Satır Notu</th>
                    {!readOnly && <th style={{ width: 40 }} />}
                  </tr>
                </thead>
                <tbody>
                  {draft.lines.map(line => (
                    <tr key={line.key}>
                      {rule.detailKinds.length > 1 && (
                        <td>
                          <CFormSelect
                            size="sm"
                            aria-label="Kart türü"
                            disabled={readOnly}
                            value={line.accountKind}
                            onChange={event => patchLine(line.key, { accountKind: event.target.value as FinanceAccountKind, accountId: null })}
                          >
                            {rule.detailKinds.map(kind => <option key={kind} value={kind}>{kindLabels[kind]}</option>)}
                          </CFormSelect>
                        </td>
                      )}
                      <td>
                        <CFormSelect
                          size="sm"
                          aria-label="Kart"
                          disabled={readOnly}
                          value={line.accountId ?? ''}
                          onChange={event => pickAccount(line, event.target.value)}
                        >
                          <option value="">Seçiniz</option>
                          {lookups[line.accountKind].map(option => <option key={option.id} value={option.id}>{option.label}</option>)}
                        </CFormSelect>
                      </td>
                      {rule.headerSide ? (
                        <td>
                          <CFormInput
                            size="sm"
                            type="number"
                            min="0"
                            step="0.01"
                            className="text-end"
                            aria-label="Tutar"
                            disabled={readOnly}
                            value={line.amount}
                            onChange={event => patchLine(line.key, { amount: event.target.value })}
                          />
                        </td>
                      ) : (
                        <>
                          <td>
                            <CFormInput
                              size="sm"
                              type="number"
                              min="0"
                              step="0.01"
                              className="text-end"
                              aria-label="Borç"
                              disabled={readOnly}
                              value={line.debit}
                              onChange={event => patchLine(line.key, { debit: event.target.value, credit: event.target.value ? '' : line.credit })}
                            />
                          </td>
                          <td>
                            <CFormInput
                              size="sm"
                              type="number"
                              min="0"
                              step="0.01"
                              className="text-end"
                              aria-label="Alacak"
                              disabled={readOnly}
                              value={line.credit}
                              onChange={event => patchLine(line.key, { credit: event.target.value, debit: event.target.value ? '' : line.debit })}
                            />
                          </td>
                        </>
                      )}
                      {isExpenseType(draft.documentType) && (
                        <td>
                          <CFormSelect
                            size="sm"
                            aria-label="KDV oranı"
                            disabled={readOnly}
                            value={line.vatRate}
                            onChange={event => patchLine(line.key, { vatRate: event.target.value })}
                          >
                            {['0', '1', '10', '20'].map(rate => <option key={rate} value={rate}>%{rate}</option>)}
                          </CFormSelect>
                        </td>
                      )}
                      <td>
                        <CFormInput
                          size="sm"
                          maxLength={250}
                          aria-label="Satır notu"
                          disabled={readOnly}
                          value={line.note}
                          onChange={event => patchLine(line.key, { note: event.target.value })}
                        />
                      </td>
                      {!readOnly && (
                        <td>
                          <CButton
                            type="button"
                            size="sm"
                            color="light"
                            aria-label="Satırı sil"
                            disabled={draft.lines.length === 1}
                            onClick={() => setDraft(current => ({ ...current, lines: current.lines.filter(item => item.key !== line.key) }))}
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

            <div className="d-flex flex-wrap justify-content-between align-items-center gap-2">
              {!readOnly ? (
                <CButton
                  id="finance-document-add-line"
                  type="button"
                  size="sm"
                  color="light"
                  className="tasko-btn-outline"
                  onClick={() => setDraft(current => ({
                    ...current,
                    lines: [...current.lines, blankLine(rules[current.documentType].detailKinds[0], isExpenseType(current.documentType) ? '20' : '')],
                  }))}
                >
                  <Plus size={14} aria-hidden="true" />
                  <span>Satır Ekle</span>
                </CButton>
              ) : <span />}
              <div id="finance-document-totals" className="small text-end">
                <span className="me-3">Borç: <strong>{money(sum.debit)}</strong></span>
                <span className="me-3">Alacak: <strong>{money(sum.credit)}</strong></span>{' '}
                {rule.requiresBalance && !rule.headerSide && (
                  <span className={difference === 0 ? 'text-success' : 'text-danger'}>Fark: <strong>{money(difference)}</strong></span>
                )}
                {isExpenseType(draft.documentType) && <span>İçindeki KDV: <strong>{money(vatTotal)}</strong></span>}
              </div>
            </div>
          </div>
        )}
        detailTab={(
          <div className="d-flex flex-column gap-3">
            <div>
              <CFormLabel htmlFor="finance-document-description">Açıklama</CFormLabel>
              <CFormTextarea
                id="finance-document-description"
                rows={3}
                maxLength={500}
                disabled={readOnly}
                value={draft.description}
                onChange={event => setDraft(current => ({ ...current, description: event.target.value }))}
              />
            </div>
            <p className="small text-body-secondary mb-0">
              {rule.hint} Taslak fiş kasa, banka ve cari bakiyesini değiştirmez; "İşle" ile deftere yazılır.
              İşlenmiş fiş değiştirilemez ve silinemez.
            </p>
          </div>
        )}
      />
      {importOpen && (
        <FinanceImportModal
          resource="FinanceDocuments"
          onClose={() => setImportOpen(false)}
          onImported={result => {
            setMessage(`${result.created.length} taslak fiş Excel'den aktarıldı (${result.created.join(', ')}). Kontrol edip satır menüsünden "İşle"yi seçin.`);
            load();
          }}
        />
      )}
    </>
  );
}
