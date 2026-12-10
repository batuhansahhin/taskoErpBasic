import { useEffect, useMemo, useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import {
  CAlert,
  CButton,
  CCol,
  CFormInput,
  CFormLabel,
  CFormSelect,
  CInputGroup,
  CRow,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import {
  CheckCircle2,
  Download,
  Eye,
  FileSpreadsheet,
  List,
  PackageMinus,
  PackagePlus,
  Pencil,
  Plus,
  Printer,
  Trash2,
  Upload,
} from 'lucide-react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import { saveParty } from '../finance/api/financeApi';
import { AdornedSelect } from '../../shared/components/AdornedSelect';
import { EntityLookupModal, partyLookupColumns, productLookupColumns } from '../../shared/components/EntityLookupModal';
import {
  type ErpActiveFilterChip,
  type ErpFormExtraAction,
  ErpFormShell,
  type ErpListColumn,
  ErpListView,
  ErpQuickModal,
  type ErpRowActionItem,
  ErpStatusBadge,
} from '../../shared/components/coreui';
import { errorText } from '../../shared/api/httpClient';
import { money, todayInput } from '../../shared/utils/formatters';
import {
  attachStockCardBarcode,
  createStockCard,
  createStockEntry,
  downloadStockEntryExcelTemplate,
  getStockCard,
  getStockCardForm,
  getStockEntry,
  getStockEntryLookups,
  listStockCards,
  listStockEntries,
  listSuppliers,
  parseStockEntryExcel,
  postStockEntry,
  type StockCardFormCategory,
  type StockEntryCardLookup,
  type StockEntryDetail,
  type StockEntryExcelError,
  type StockEntryExcelLine,
  type StockEntryLine,
  type StockEntryLookups,
} from './api/inventoryApi';

type ReceiptLine = {
  key: string;
  stockCardId: string;
  code: string;
  name: string;
  barcode: string;
  quantity: string;
  unitCost: string;
  previousCost: number;
  note: string;
};

type StockEntryRow = {
  id: number;
  documentNo: string;
  documentDate: string;
  warehouseId?: number;
  warehouseName: string;
  status: string;
  totalQuantity: number;
  inQuantity?: number;
  outQuantity?: number;
  postedStockQuantity: number;
  currentAccountEntryCount: number;
  description?: string | null;
};

type SupplierModalRow = {
  id: number;
  code: string;
  name: string;
  phone: string | null;
  balance: number | null;
};

function same(left: string, right: string) {
  return left.trim().toLocaleLowerCase('tr-TR') === right.trim().toLocaleLowerCase('tr-TR');
}

function cardBarcodes(card: Pick<StockEntryCardLookup, 'barcode' | 'barcodes'>): string[] {
  const listed = Array.isArray(card.barcodes) ? card.barcodes : [];
  return [...listed, card.barcode].filter((code): code is string => Boolean(code));
}

function onHand(card: StockEntryCardLookup | undefined, warehouseId: string) {
  const row = (card?.balances ?? []).find(item => String(item.warehouseId) === String(warehouseId));
  return Number(row?.quantity ?? 0);
}

function useBodyHost() {
  const [host, setHost] = useState<HTMLDivElement | null>(null);
  useEffect(() => {
    const node = document.createElement('div');
    document.body.appendChild(node);
    setHost(node);
    return () => node.remove();
  }, []);
  return host;
}

const voucherMeta: Record<string, { title: string; isOut: boolean }> = {
  ManualEntry: { title: 'Manuel Giriş', isOut: false },
  OpeningEntry: { title: 'Devir Girişi', isOut: false },
};

export function GoodsReceiptPage({ initialType = 'ManualEntry' }: { initialType?: string } = {}) {
  const navigate = useNavigate();
  const { formDisplayMode } = useUiPreferences();
  const [searchParams] = useSearchParams();
  const resolvedType = searchParams.get('tip') || initialType;
  const barcodeRef = useRef<HTMLInputElement>(null);
  const excelFileRef = useRef<HTMLInputElement>(null);
  const host = useBodyHost();

  const [viewMode, setViewMode] = useState<'list' | 'form'>('list');
  const [lookups, setLookups] = useState<StockEntryLookups>({ warehouses: [], stockCards: [], suppliers: [] });
  const [rows, setRows] = useState<StockEntryRow[]>([]);
  const [documentType, setDocumentType] = useState(voucherMeta[resolvedType] ? resolvedType : 'ManualEntry');

  // List filters
  const [search, setSearch] = useState('');
  const [warehouseFilter, setWarehouseFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState('all');
  const [dateFrom, setDateFrom] = useState('');
  const [dateTo, setDateTo] = useState('');

  // Form state
  const [date, setDate] = useState(todayInput);
  const [warehouseId, setWarehouseId] = useState('');
  const [description, setDescription] = useState('');
  const [supplierId, setSupplierId] = useState('');
  const [lines, setLines] = useState<ReceiptLine[]>([]);
  // Excel birleştirmesi güncel satırları await sonrasında okur; sayaçlar setState güncelleyicisinin dışında hesaplanır.
  const linesRef = useRef<ReceiptLine[]>([]);
  useEffect(() => {
    linesRef.current = lines;
  }, [lines]);
  const [finder, setFinder] = useState('');
  const [selectedCardId, setSelectedCardId] = useState<number | null>(null);
  const [unknown, setUnknown] = useState('');

  // Modals & lookups
  const [picker, setPicker] = useState<'select' | 'bind' | ''>('');
  const [supplierLookup, setSupplierLookup] = useState(false);
  const [supplierRows, setSupplierRows] = useState<SupplierModalRow[]>([]);
  const [salePrices, setSalePrices] = useState<Record<number, number>>({});
  const [supplierOpen, setSupplierOpen] = useState(false);
  const [supplierName, setSupplierName] = useState('');
  const [supplierTaxNumber, setSupplierTaxNumber] = useState('');
  const [newOpen, setNewOpen] = useState(false);
  const [categories, setCategories] = useState<StockCardFormCategory[]>([]);
  const [newCard, setNewCard] = useState({ categoryId: '', name: '' });
  const [detail, setDetail] = useState<StockEntryDetail | null>(null);
  const [labels, setLabels] = useState<ReceiptLine[] | null>(null);
  const [excelErrors, setExcelErrors] = useState<StockEntryExcelError[]>([]);
  const [excelInfo, setExcelInfo] = useState('');
  const [suggestOpen, setSuggestOpen] = useState(false);
  const [suggestIndex, setSuggestIndex] = useState(-1);

  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);

  const load = async (targetType = documentType) => {
    const [lookupResult, listResult] = await Promise.all([
      getStockEntryLookups(),
      listStockEntries(targetType),
    ]);
    setLookups(lookupResult);
    setRows((listResult ?? []) as StockEntryRow[]);
    setWarehouseId(current => current || String(lookupResult.warehouses[0]?.id ?? ''));
    return lookupResult;
  };

  useEffect(() => {
    const next = searchParams.get('tip') || initialType;
    if (voucherMeta[next]) {
      setDocumentType(next);
      setViewMode('list');
      setError('');
      setMessage('');
    }
  }, [initialType, searchParams]);

  useEffect(() => {
    load(documentType).catch(reason => setError(errorText(reason)));
  }, [documentType]);

  useEffect(() => {
    document.body.classList.toggle('shelf-print', Boolean(labels));
    return () => document.body.classList.remove('shelf-print');
  }, [labels]);

  const focusBarcode = () => {
    requestAnimationFrame(() => barcodeRef.current?.focus());
  };

  const openNewForm = () => {
    setError('');
    setMessage('');
    setDate(todayInput());
    setDescription('');
    setSupplierId('');
    setLines([]);
    setFinder('');
    setUnknown('');
    setSelectedCardId(null);
    setExcelErrors([]);
    setExcelInfo('');
    setViewMode('form');
    focusBarcode();
  };

  const cardOf = (stockCardId: string) => lookups.stockCards.find(card => String(card.id) === String(stockCardId));

  const pushCard = (card: StockEntryCardLookup) => {
    setLines(current => {
      const existing = current.find(line => String(line.stockCardId) === String(card.id));
      if (existing) {
        const quantity = (Number(existing.quantity) || 0) + 1;
        return current.map(line => (line.key === existing.key ? { ...line, quantity: String(quantity) } : line));
      }

      const previous = Number(card.lastUnitCost || 0);
      return [...current, {
        key: crypto.randomUUID(),
        stockCardId: String(card.id),
        code: card.code,
        name: card.name,
        barcode: card.barcode || cardBarcodes(card)[0] || '',
        quantity: '1',
        unitCost: previous ? String(previous) : '',
        previousCost: previous,
        note: '',
      }];
    });
    setSelectedCardId(Number(card.id));
    setFinder('');
    setSuggestOpen(false);
    setSuggestIndex(-1);
    setUnknown('');
    setError('');
    focusBarcode();
  };

  const suggestions = useMemo(() => {
    const term = finder.trim().toLocaleLowerCase('tr-TR');
    if (term.length < 2) return [];
    const rank = (card: StockEntryCardLookup) => {
      const keys = [card.code, ...cardBarcodes(card)].map(key => key.toLocaleLowerCase('tr-TR'));
      if (keys.includes(term)) return 0;
      if (keys.some(key => key.startsWith(term)) || card.name.toLocaleLowerCase('tr-TR').startsWith(term)) return 1;
      return 2;
    };
    return lookups.stockCards
      .filter(card => [card.name, card.code, ...cardBarcodes(card)].some(value => value.toLocaleLowerCase('tr-TR').includes(term)))
      .sort((left, right) => rank(left) - rank(right) || left.name.localeCompare(right.name, 'tr-TR'))
      .slice(0, 8);
  }, [finder, lookups.stockCards]);

  /** Enter: tam barkod/kod eşleşmesi doğrudan eklenir (okuyucu akışı); oklarla seçilen öneri eklenir; tek öneri varsa ve terim yalnız rakam değilse o eklenir. */
  const scan = () => {
    const term = finder.trim();
    if (!term) return;
    const exact = lookups.stockCards.find(card => [card.code, ...cardBarcodes(card)].some(code => same(code, term)));
    if (exact) {
      pushCard(exact);
      return;
    }
    const picked = suggestIndex >= 0 ? suggestions[suggestIndex] : suggestions.length === 1 && !/^\d+$/.test(term) ? suggestions[0] : undefined;
    if (picked) {
      pushCard(picked);
      return;
    }
    setUnknown(term);
    setFinder('');
    setSuggestOpen(false);
    focusBarcode();
  };

  const onFinderKey = (event: React.KeyboardEvent<HTMLInputElement>) => {
    if (event.key === 'ArrowDown' && suggestions.length > 0) {
      event.preventDefault();
      setSuggestOpen(true);
      setSuggestIndex(index => Math.min(suggestions.length - 1, index + 1));
    } else if (event.key === 'ArrowUp' && suggestions.length > 0) {
      event.preventDefault();
      setSuggestIndex(index => Math.max(-1, index - 1));
    } else if (event.key === 'Escape') {
      setSuggestOpen(false);
      setSuggestIndex(-1);
    } else if (event.key === 'Enter') {
      event.preventDefault();
      scan();
    }
  };

  /** Excel satırlarını forma ekler: aynı kart ve aynı maliyet (veya boş maliyet) birleşir; farklı maliyet ayrı satırda kalır. */
  const mergeExcelLines = (incoming: StockEntryExcelLine[]) => {
    let merged = 0;
    const splitCards = new Set<number>();
    const next = [...linesRef.current];
    for (const row of incoming) {
      const cost = row.unitCost ?? null;
      const sameCard = next.filter(line => Number(line.stockCardId) === row.stockCardId);
      const target = sameCard.find(line => cost === null || line.unitCost === '' || Math.abs(Number(line.unitCost) - cost) < 0.0001);
      if (target) {
        merged += 1;
        const index = next.indexOf(target);
        const notes = [target.note, row.note ?? ''].filter(Boolean).join('; ').slice(0, 250);
        next[index] = {
          ...target,
          quantity: String((Number(target.quantity) || 0) + row.quantity),
          unitCost: target.unitCost === '' && cost !== null ? String(cost) : target.unitCost,
          note: notes,
        };
        continue;
      }
      if (sameCard.length > 0) splitCards.add(row.stockCardId);
      const card = cardOf(String(row.stockCardId));
      next.push({
        key: crypto.randomUUID(),
        stockCardId: String(row.stockCardId),
        code: row.code,
        name: row.name,
        barcode: row.barcode || (card ? cardBarcodes(card)[0] ?? '' : ''),
        quantity: String(row.quantity),
        unitCost: cost === null ? '' : String(cost),
        previousCost: Number(card?.lastUnitCost || 0),
        note: row.note ?? '',
      });
    }
    linesRef.current = next;
    setLines(next);
    return { merged, split: splitCards.size };
  };

  const importExcel = async (file: File) => {
    setSaving(true);
    setError('');
    setExcelErrors([]);
    setExcelInfo('');
    try {
      const result = await parseStockEntryExcel(file);
      const { merged, split } = mergeExcelLines(result.lines);
      setExcelErrors(result.errors);
      const parts = [`${result.lines.length} satır aktarıldı`];
      if (merged > 0) parts.push(`${merged} satır aynı ürünle birleşti (miktar toplandı)`);
      if (split > 0) parts.push(`${split} ürün farklı maliyetle ayrı satırda`);
      if (result.errors.length > 0) parts.push(`${result.errors.length} satır hatalı, aktarılmadı`);
      setExcelInfo(`${parts.join(' · ')}.`);
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
      if (excelFileRef.current) excelFileRef.current.value = '';
    }
  };

  const rememberCard = (card: StockEntryCardLookup) => {
    setLookups(current => ({
      ...current,
      stockCards: current.stockCards.some(item => item.id === card.id)
        ? current.stockCards.map(item => (item.id === card.id ? { ...item, ...card } : item))
        : [...current.stockCards, card],
    }));
  };

  const bindBarcode = async (card: StockEntryCardLookup) => {
    setSaving(true);
    setError('');
    try {
      await attachStockCardBarcode(card.id, unknown);
      const next = { ...card, barcodes: [...cardBarcodes(card), unknown] };
      rememberCard(next);
      pushCard(next);
      setPicker('');
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const openNewCard = async () => {
    setNewOpen(true);
    setNewCard({ categoryId: '', name: '' });
    try {
      const form = await getStockCardForm();
      const items = form.categories ?? [];
      setCategories(items);
      setNewCard({ categoryId: String(items[0]?.id ?? ''), name: '' });
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const createCard = async () => {
    const category = categories.find(item => String(item.id) === newCard.categoryId);
    const barcodeValue = (unknown || finder).trim();
    if (!category || !newCard.name.trim()) return;
    setSaving(true);
    setError('');
    try {
      const vat = Number(category.defaultVatRate ?? 20);
      const createdId = await createStockCard({
        categoryId: category.id,
        name: newCard.name.trim(),
        barcode: barcodeValue,
        cardType: category.cardType,
        unitCode: category.unitCode,
        canPurchase: category.canPurchase,
        canSell: category.canSell,
        purchaseVatRate: vat,
        salesVatRate: vat,
      });
      const card = await getStockCard(createdId);
      const row: StockEntryCardLookup = {
        id: card.id,
        code: card.code,
        name: card.name,
        barcode: card.barcode || barcodeValue,
        barcodes: [card.barcode || barcodeValue],
        title: `${card.code} — ${card.name}`,
        lastUnitCost: 0,
        balances: [],
      };
      rememberCard(row);
      pushCard(row);
      setNewOpen(false);
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const addSupplier = async () => {
    if (!supplierName.trim()) return;
    setSaving(true);
    setError('');
    try {
      const id = await saveParty('Suppliers', {
        name: supplierName.trim(),
        title: supplierName.trim(),
        partyKind: 'Company',
        taxNumber: supplierTaxNumber,
        usedOnInvoice: true,
        onlineReconciliation: false,
        isEInvoiceTaxpayer: false,
        isEDespatchTaxpayer: false,
        paymentTermDays: 0,
        discountRate: 0,
        vatExempt: false,
        addresses: [],
        contacts: [],
        contactPersons: [],
        bankAccounts: [],
        infoNotes: [],
        contracts: [],
      });
      const lookupResult = await load();
      setSupplierId(String(id));
      if (id != null && !lookupResult.suppliers?.some(item => item.id === id)) {
        setLookups(current => ({
          ...current,
          suppliers: [...(current.suppliers ?? []), { id, title: supplierName.trim() }],
        }));
      }
      setSupplierName('');
      setSupplierTaxNumber('');
      setSupplierOpen(false);
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const save = async (printLabels: boolean) => {
    const ready = lines.filter(line => line.stockCardId && Number(line.quantity) > 0);
    if (ready.length === 0) {
      setError('En az bir ürün okutun.');
      return;
    }
    setSaving(true);
    setError('');
    setMessage('');
    try {
      await createStockEntry({
        documentType,
        documentDate: date,
        warehouseId: Number(warehouseId),
        description,
        supplierId: supplierId ? Number(supplierId) : null,
        lines: ready.map(line => ({
          stockCardId: Number(line.stockCardId),
          quantity: Number(line.quantity),
          unitCost: Number(line.unitCost || 0),
          note: line.note.trim() || null,
        })),
      });
      if (printLabels) setLabels(ready);
      setDescription('');
      setLines([]);
      setFinder('');
      setMessage(
        documentType === 'OpeningEntry'
          ? 'Devir taslağı kaydedildi. Stok henüz değişmedi.'
          : 'Taslak kaydedildi. Stok ve cari henüz değişmedi.',
      );
      await load();
      setViewMode('list');
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const post = async (id: number) => {
    setError('');
    setMessage('');
    try {
      await postStockEntry(id);
      setMessage(activeMeta.isOut
        ? 'Belge işlendi. Stok çıkışı tamamlandı.'
        : 'Belge işlendi. Stok arttı; tedarikçi seçildiyse cari borç yazıldı.');
      setDetail(null);
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const openDetail = async (id: number) => {
    setError('');
    try {
      setDetail(await getStockEntry(id));
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  useEffect(() => {
    if (!picker) return undefined;
    let cancelled = false;
    listStockCards()
      .then(cardRows => {
        if (cancelled) return;
        const next: Record<number, number> = {};
        (cardRows ?? []).forEach(row => { next[row.id] = Number(row.storePrice ?? 0); });
        setSalePrices(next);
      })
      .catch(() => undefined);
    return () => { cancelled = true; };
  }, [picker]);

  const openSuppliers = () => {
    listSuppliers()
      .then(list => setSupplierRows((list ?? []).map(row => ({
        id: row.id,
        code: row.code,
        name: row.name,
        phone: null,
        balance: null,
      }))))
      .catch(reason => setError(errorText(reason)));
    setSupplierLookup(true);
  };

  const activeMeta = voucherMeta[documentType] ?? voucherMeta.ManualEntry;

  const filteredRows = useMemo(() => {
    const needle = search.trim().toLocaleLowerCase('tr-TR');
    return rows.filter(row => {
      if (warehouseFilter && String(row.warehouseName) !== warehouseFilter) return false;
      if (statusFilter !== 'all' && row.status !== statusFilter) return false;
      if (dateFrom && String(row.documentDate).slice(0, 10) < dateFrom) return false;
      if (dateTo && String(row.documentDate).slice(0, 10) > dateTo) return false;
      if (!needle) return true;
      return [row.documentNo, row.warehouseName, row.description]
        .filter(Boolean)
        .some(value => String(value).toLocaleLowerCase('tr-TR').includes(needle));
    });
  }, [rows, search, warehouseFilter, statusFilter, dateFrom, dateTo]);

  const activeFilters = useMemo<ErpActiveFilterChip[]>(() => {
    const chips: ErpActiveFilterChip[] = [];
    if (warehouseFilter) {
      chips.push({ key: 'warehouse', label: `Depo: ${warehouseFilter}`, onRemove: () => setWarehouseFilter('') });
    }
    if (statusFilter !== 'all') {
      chips.push({
        key: 'status',
        label: `Durum: ${statusFilter === 'Posted' ? 'İşlendi' : 'Taslak'}`,
        onRemove: () => setStatusFilter('all'),
      });
    }
    if (dateFrom) {
      chips.push({ key: 'dateFrom', label: `Başlangıç: ${dateFrom}`, onRemove: () => setDateFrom('') });
    }
    if (dateTo) {
      chips.push({ key: 'dateTo', label: `Bitiş: ${dateTo}`, onRemove: () => setDateTo('') });
    }
    return chips;
  }, [warehouseFilter, statusFilter, dateFrom, dateTo]);

  const resetFilters = () => {
    setWarehouseFilter('');
    setStatusFilter('all');
    setDateFrom('');
    setDateTo('');
  };

  const columns = useMemo<ErpListColumn<StockEntryRow>[]>(() => [
    {
      key: 'documentNo',
      label: 'Belge No',
      locked: true,
      render: row => <span className="font-monospace fw-semibold">{row.documentNo}</span>,
      sortValue: row => row.documentNo,
      filter: { type: 'text', value: row => row.documentNo },
    },
    {
      key: 'documentDate',
      label: 'Tarih',
      render: row => <span className="font-monospace">{String(row.documentDate).slice(0, 10)}</span>,
      sortValue: row => String(row.documentDate).slice(0, 10),
      filter: { type: 'text', value: row => String(row.documentDate).slice(0, 10) },
    },
    {
      key: 'warehouseName',
      label: 'Depo',
      render: row => row.warehouseName,
      sortValue: row => row.warehouseName,
      filter: { type: 'text', value: row => row.warehouseName },
    },
    {
      key: 'status',
      label: 'Durum',
      render: row => (
        <ErpStatusBadge
          tone={row.status === 'Posted' ? 'success' : 'warning'}
          label={row.status === 'Posted' ? 'İşlendi' : 'Taslak'}
        />
      ),
      sortValue: row => (row.status === 'Posted' ? 'İşlendi' : 'Taslak'),
      filter: {
        type: 'select',
        options: [
          { value: 'Draft', label: 'Taslak' },
          { value: 'Posted', label: 'İşlendi' },
        ],
        value: row => row.status,
      },
    },
    {
      key: 'totalQuantity',
      label: 'Miktar',
      align: 'end',
      render: row => <span className="font-monospace">{row.totalQuantity}</span>,
      sortValue: row => row.totalQuantity,
    },
    {
      key: 'postedStockQuantity',
      label: 'İşlenen Stok',
      align: 'end',
      render: row => <span className="font-monospace">{row.postedStockQuantity}</span>,
      sortValue: row => row.postedStockQuantity,
    },
    {
      key: 'currentAccountEntryCount',
      label: 'Cari Hareket',
      align: 'end',
      defaultHidden: activeMeta.isOut,
      render: row => <span className="font-monospace">{row.currentAccountEntryCount}</span>,
      sortValue: row => row.currentAccountEntryCount,
    },
  ], [activeMeta.isOut]);

  const rowActions = (row: StockEntryRow): ErpRowActionItem[] => {
    const items: ErpRowActionItem[] = [
      {
        key: 'inspect',
        label: 'İncele',
        icon: <Eye size={14} />,
        onClick: () => openDetail(row.id),
      },
    ];
    if (row.status === 'Draft') {
      items.push(
        { type: 'divider', key: 'div-post' },
        {
          key: 'post',
          label: 'Onayla / İşle',
          icon: <CheckCircle2 size={14} />,
          onClick: () => post(row.id),
        },
      );
    }
    return items;
  };

  const receiptRows = lookups.stockCards.map(card => ({
    ...card,
    onHand: onHand(card, warehouseId),
    storePrice: salePrices[card.id] ?? null,
  }));

  const warehouseNames = useMemo(() => {
    const set = new Set<string>();
    rows.forEach(row => { if (row.warehouseName) set.add(row.warehouseName); });
    return Array.from(set).sort((a, b) => a.localeCompare(b, 'tr-TR'));
  }, [rows]);

  const itemCount = lines.length;
  const quantityTotal = lines.reduce((sum, line) => sum + (Number(line.quantity) || 0), 0);
  const grandTotal = lines.reduce((sum, line) => sum + ((Number(line.quantity) || 0) * (Number(line.unitCost) || 0)), 0);

  const overlays = (
    <>
      {picker && (
        <EntityLookupModal
          title={picker === 'bind' ? `Barkodu bağla: ${unknown}` : 'Stok Kartı Seçiniz'}
          dialogId="receipt-picker"
          titleId="receipt-picker-title"
          searchId="receipt-picker-search"
          rows={receiptRows}
          columns={productLookupColumns}
          rowKey={card => card.id}
          searchText={card => [card.name, card.code, card.title, card.barcode, ...(card.barcodes ?? [])].filter(Boolean).join(' ')}
          onClose={() => setPicker('')}
          onConfirm={card => (picker === 'bind' ? bindBarcode(card) : (pushCard(card), setPicker('')))}
        />
      )}

      {supplierLookup && (
        <EntityLookupModal
          title="Tedarikçi Seçiniz"
          dialogId="receipt-supplier-picker"
          rows={supplierRows}
          columns={partyLookupColumns}
          rowKey={row => row.id}
          searchText={row => [row.code, row.name].filter(Boolean).join(' ')}
          onClose={() => setSupplierLookup(false)}
          onConfirm={row => { setSupplierId(String(row.id)); setSupplierLookup(false); }}
        />
      )}

      <ErpQuickModal
        visible={supplierOpen}
        title="Hızlı Tedarikçi"
        size="sm"
        onClose={() => setSupplierOpen(false)}
        footer={(
          <>
            <CButton size="sm" color="light" className="tasko-btn-outline" onClick={() => setSupplierOpen(false)}>Vazgeç</CButton>
            <CButton size="sm" color="primary" disabled={saving || !supplierName.trim() || supplierTaxNumber.length !== 10} onClick={addSupplier}>Kaydet</CButton>
          </>
        )}
      >
        <div className="tasko-calm-form">
          <CFormLabel htmlFor="supplier-quick-name">Ünvan</CFormLabel>
          <CFormInput
            id="supplier-quick-name"
            size="sm"
            value={supplierName}
            maxLength={200}
            onChange={event => setSupplierName(event.target.value)}
          />
          <CFormLabel htmlFor="supplier-quick-tax-number" className="mt-3">VKN</CFormLabel>
          <CFormInput
            id="supplier-quick-tax-number"
            size="sm"
            inputMode="numeric"
            maxLength={10}
            value={supplierTaxNumber}
            onChange={event => setSupplierTaxNumber(event.target.value.replace(/\D/g, ''))}
          />
          <div className="form-text">10 hane. Diğer kart bilgileri Tedarikçi Kartları ekranından tamamlanır.</div>
        </div>
      </ErpQuickModal>

      <ErpQuickModal
        visible={newOpen}
        title="Hızlı Yeni Stok Kartı"
        subtitle={unknown || finder ? `Barkod: ${unknown || finder}` : undefined}
        size="sm"
        onClose={() => setNewOpen(false)}
        footer={(
          <>
            <CButton size="sm" color="light" className="tasko-btn-outline" onClick={() => setNewOpen(false)}>Vazgeç</CButton>
            <CButton size="sm" color="primary" disabled={saving || !newCard.categoryId || !newCard.name.trim()} onClick={createCard}>
              Kartı Aç ve Satıra Ekle
            </CButton>
          </>
        )}
      >
        <div className="d-flex flex-column gap-3 tasko-calm-form">
          <div>
            <CFormLabel htmlFor="receipt-new-category">Grup / Kategori</CFormLabel>
            <CFormSelect
              id="receipt-new-category"
              size="sm"
              value={newCard.categoryId}
              onChange={event => setNewCard(current => ({ ...current, categoryId: event.target.value }))}
            >
              {categories.map(category => (
                <option key={category.id} value={category.id}>{category.code} — {category.name}</option>
              ))}
            </CFormSelect>
          </div>
          <div>
            <CFormLabel htmlFor="receipt-new-name">Ürün Adı</CFormLabel>
            <CFormInput
              id="receipt-new-name"
              size="sm"
              value={newCard.name}
              maxLength={200}
              onChange={event => setNewCard(current => ({ ...current, name: event.target.value }))}
            />
          </div>
        </div>
      </ErpQuickModal>

      <ErpQuickModal
        visible={Boolean(detail)}
        title={detail?.documentNo ?? 'Belge Detayı'}
        subtitle={detail ? `${String(detail.documentDate).slice(0, 10)} · ${detail.warehouseName}${detail.description ? ` · ${detail.description}` : ''}` : undefined}
        size="lg"
        onClose={() => setDetail(null)}
        footer={(
          <>
            <CButton size="sm" color="light" className="tasko-btn-outline" onClick={() => setDetail(null)}>Kapat</CButton>
            {detail?.status === 'Draft' && (
              <CButton size="sm" color="primary" onClick={() => post(detail.id)}>
                <CheckCircle2 size={14} className="me-1" />
                Onayla / İşle
              </CButton>
            )}
          </>
        )}
      >
        {detail && (
          <div className="d-flex flex-column gap-3">
            <div className="d-flex align-items-center justify-content-between">
              <ErpStatusBadge
                tone={detail.status === 'Posted' ? 'success' : 'warning'}
                label={detail.status === 'Posted' ? 'İşlendi' : 'Taslak'}
              />
              <span className="small text-body-secondary">
                {(detail.lines ?? []).length} satır
              </span>
            </div>
            <CTable small hover responsive className="tasko-cui-table mb-0">
              <CTableHead>
                <CTableRow>
                  <CTableHeaderCell>Ürün</CTableHeaderCell>
                  <CTableHeaderCell>Barkod</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Miktar</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Birim Maliyet</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Tutar</CTableHeaderCell>
                </CTableRow>
              </CTableHead>
              <CTableBody>
                {(detail.lines ?? []).map((line: StockEntryLine, idx: number) => (
                  <CTableRow key={`${line.code}-${line.barcode}-${idx}`}>
                    <CTableDataCell>
                      {line.code} — {line.name}
                      {line.note && <small className="d-block text-body-secondary">{line.note}</small>}
                    </CTableDataCell>
                    <CTableDataCell className="font-monospace">{line.barcode || '—'}</CTableDataCell>
                    <CTableDataCell className="text-end font-monospace">{line.quantity}</CTableDataCell>
                    <CTableDataCell className="text-end font-monospace">{money(line.unitCost)}</CTableDataCell>
                    <CTableDataCell className="text-end font-monospace fw-semibold">{money(line.quantity * line.unitCost)}</CTableDataCell>
                  </CTableRow>
                ))}
              </CTableBody>
            </CTable>
          </div>
        )}
      </ErpQuickModal>

      {host && labels && createPortal(
        <div id="shelf-labels">
          <div className="no-print picker-screen">
            <div className="picker-panel">
              <header className="d-flex align-items-center justify-content-between gap-2">
                <h2 className="h6 mb-0">Raf etiketleri</h2>
                <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setLabels(null)}>Kapat</CButton>
              </header>
              <p className="small text-body-secondary my-2">Girişi yapılan ürünler. Yazdır, termal yazıcıya 80 mm etiket olarak gider.</p>
              <div className="d-flex justify-content-end">
                <CButton id="shelf-label-print" type="button" size="sm" color="primary" onClick={() => window.print()}>Etiketleri Yazdır</CButton>
              </div>
            </div>
          </div>
          <div className="shelf-sheet">
            {labels.flatMap(line => {
              const copies = Math.min(10, Math.max(1, Math.round(Number(line.quantity) || 1)));
              return Array.from({ length: copies }, (_, index) => (
                <article className="shelf-label" key={`${line.key}-${index}`}>
                  <strong>{line.name}</strong>
                  <span>{line.barcode || line.code}</span>
                  <small>{line.code} · {line.quantity} adet</small>
                </article>
              ));
            })}
          </div>
        </div>,
        host,
      )}
    </>
  );

  const showList = viewMode === 'list' || formDisplayMode === 'drawer';

  const formExtraActions: ErpFormExtraAction[] = !activeMeta.isOut
    ? [
        {
          key: 'save-print',
          label: 'Kaydet ve Raf Etiketlerini Yazdır',
          icon: <Printer size={14} aria-hidden="true" />,
          disabled: saving,
          onClick: () => save(true),
        },
      ]
    : [];

  return (
    <>
      {showList && (
        <ErpListView<StockEntryRow>
          storageKey={`tasko.cols.stockEntry.${documentType}`}
          tableId="stock-entry-list"
          searchId="stock-entry-search"
          icon={activeMeta.isOut ? <PackageMinus size={18} /> : <PackagePlus size={18} />}
          title={activeMeta.title}
          subtitle={`${filteredRows.length} belge · ${activeMeta.isOut ? 'Stok çıkış fişleri' : 'Stok giriş fişleri'}`}
          error={viewMode === 'list' ? error : ''}
          message={message}
          searchValue={search}
          searchPlaceholder="Belge no, depo veya açıklama ara..."
          onSearchChange={setSearch}
          activeFilters={activeFilters}
          onResetFilters={resetFilters}
          headerActions={(
            <>
              <CButton
                id="stock-entry-list-excel-template"
                type="button"
                size="sm"
                color="light"
                className="tasko-btn-outline"
                onClick={() => downloadStockEntryExcelTemplate().catch(reason => setError(errorText(reason)))}
              >
                <Download size={14} aria-hidden="true" />
                <span>Taslak Excel İndir</span>
              </CButton>
              <CButton
                id="stock-entry-list-excel-import"
                type="button"
                size="sm"
                color="light"
                className="tasko-btn-outline"
                disabled={saving}
                onClick={() => excelFileRef.current?.click()}
              >
                <Upload size={14} aria-hidden="true" />
                <span>Excel'den İçeri Al</span>
              </CButton>
              <CButton type="button" size="sm" color="primary" onClick={openNewForm}>
                <Plus size={14} aria-hidden="true" />
                <span>Yeni {activeMeta.title}</span>
              </CButton>
            </>
          )}
          drawerFilters={(
            <>
              <div>
                <CFormLabel htmlFor="stock-entry-type">Belge Türü</CFormLabel>
                <CFormSelect
                  id="stock-entry-type"
                  size="sm"
                  value={documentType}
                  onChange={event => setDocumentType(event.target.value)}
                >
                  <option value="ManualEntry">Manuel Giriş</option>
                  <option value="OpeningEntry">Devir Girişi</option>
                </CFormSelect>
              </div>
              <div>
                <CFormLabel htmlFor="stock-entry-filter-warehouse">Depo</CFormLabel>
                <CFormSelect
                  id="stock-entry-filter-warehouse"
                  size="sm"
                  value={warehouseFilter}
                  onChange={event => setWarehouseFilter(event.target.value)}
                >
                  <option value="">Tüm Depolar</option>
                  {warehouseNames.map(name => (
                    <option key={name} value={name}>{name}</option>
                  ))}
                </CFormSelect>
              </div>
              <div>
                <CFormLabel htmlFor="stock-entry-filter-status">Durum</CFormLabel>
                <CFormSelect
                  id="stock-entry-filter-status"
                  size="sm"
                  value={statusFilter}
                  onChange={event => setStatusFilter(event.target.value)}
                >
                  <option value="all">Tümü</option>
                  <option value="Draft">Taslak</option>
                  <option value="Posted">İşlendi</option>
                </CFormSelect>
              </div>
              <CRow className="g-2">
                <CCol xs={6}>
                  <CFormLabel htmlFor="stock-entry-filter-from">Başlangıç</CFormLabel>
                  <CFormInput
                    id="stock-entry-filter-from"
                    type="date"
                    size="sm"
                    value={dateFrom}
                    onChange={event => setDateFrom(event.target.value)}
                  />
                </CCol>
                <CCol xs={6}>
                  <CFormLabel htmlFor="stock-entry-filter-to">Bitiş</CFormLabel>
                  <CFormInput
                    id="stock-entry-filter-to"
                    type="date"
                    size="sm"
                    value={dateTo}
                    onChange={event => setDateTo(event.target.value)}
                  />
                </CCol>
              </CRow>
            </>
          )}
          columns={columns}
          rows={filteredRows}
          rowKey={row => row.id}
          rowActions={rowActions}
          emptyText="Bu kritere uygun stok belgesi bulunamadı."
        />
      )}

      <ErpFormShell
        visible={viewMode === 'form'}
        icon={activeMeta.isOut ? <PackageMinus size={18} /> : <PackagePlus size={18} />}
        breadcrumb={['Stok Yönetimi', activeMeta.title]}
        title={`Yeni ${activeMeta.title}`}
        subtitle="Ürün arayarak tek tek ekleyin veya Excel şablonu ile toplu içeri aktarın."
        statusBadge={{ tone: 'warning', label: 'Taslak' }}
        summaryStrip={(
          <div className="d-flex flex-wrap align-items-center justify-content-between gap-3 px-3 py-2 rounded border bg-body-tertiary small">
            <div className="d-flex align-items-center gap-3">
              <span><strong>{itemCount}</strong> kalem</span>
              <span><strong>{quantityTotal}</strong> adet</span>
            </div>
            <strong id="stock-entry-total" className="font-monospace fs-6">{money(grandTotal)} TL</strong>
          </div>
        )}
        error={viewMode === 'form' ? error : ''}
        formId="stock-entry-form"
        saveButtonId="stock-entry-save"
        saveLabel="Kaydet"
        saving={saving}
        extraActions={formExtraActions}
        onClose={() => setViewMode('list')}
        onSubmit={event => { event.preventDefault(); save(false); }}
        generalTab={(
          <div className="d-flex flex-column gap-3">
            <CRow className="g-3">
              <CCol md={4}>
                <CFormLabel htmlFor="stock-entry-form-type">Belge Türü</CFormLabel>
                <CFormSelect
                  id="stock-entry-form-type"
                  size="sm"
                  value={documentType}
                  onChange={event => setDocumentType(event.target.value)}
                >
                  <option value="ManualEntry">Manuel Giriş</option>
                  <option value="OpeningEntry">Devir Girişi</option>
                </CFormSelect>
              </CCol>
              <CCol md={3}>
                <CFormLabel htmlFor="stock-entry-date">Tarih</CFormLabel>
                <CFormInput
                  id="stock-entry-date"
                  type="date"
                  size="sm"
                  value={date}
                  onChange={event => setDate(event.target.value)}
                  required
                />
              </CCol>
              <CCol md={5}>
                <CFormLabel htmlFor="stock-entry-warehouse">Depo</CFormLabel>
                <CFormSelect
                  id="stock-entry-warehouse"
                  size="sm"
                  value={warehouseId}
                  onChange={event => setWarehouseId(event.target.value)}
                  required
                >
                  {lookups.warehouses.map(warehouse => (
                    <option key={warehouse.id} value={warehouse.id}>{warehouse.title}</option>
                  ))}
                </CFormSelect>
              </CCol>
              <CCol xs={12}>
                <CFormLabel htmlFor="stock-entry-find">Ürün Ekle</CFormLabel>
                <div className="position-relative">
                <CInputGroup size="sm">
                  <CFormInput size="sm"
                    id="stock-entry-find"
                    ref={barcodeRef}
                    value={finder}
                    autoComplete="off"
                    role="combobox"
                    aria-expanded={suggestOpen && suggestions.length > 0}
                    aria-controls="stock-entry-suggestions"
                    aria-activedescendant={suggestIndex >= 0 ? `stock-entry-suggestion-${suggestIndex}` : undefined}
                    placeholder="Ürün adı, stok kodu veya barkod ile arayın..."
                    onChange={event => {
                      setFinder(event.target.value);
                      setSuggestOpen(true);
                      setSuggestIndex(-1);
                    }}
                    onFocus={() => setSuggestOpen(true)}
                    onBlur={() => setSuggestOpen(false)}
                    onKeyDown={onFinderKey}
                  />
                  <CButton
                    id="stock-entry-pick"
                    type="button"
                    color="light"
                    className="tasko-btn-outline"
                    title="Ürün Listesinden Seç"
                    aria-label="Ürün Listesinden Seç"
                    onClick={() => setPicker('select')}
                  >
                    <List size={15} />
                  </CButton>
                  <CButton
                    id="stock-entry-new"
                    type="button"
                    color="light"
                    className="tasko-btn-outline"
                    title="Hızlı Yeni Ürün Ekle"
                    aria-label="Hızlı Yeni Ürün Ekle"
                    onClick={openNewCard}
                  >
                    <Plus size={15} />
                  </CButton>
                  {selectedCardId ? (
                    <CButton
                      id="stock-entry-open"
                      type="button"
                      color="light"
                      className="tasko-btn-outline"
                      title="Seçili Kayda Git"
                      aria-label="Seçili Kayda Git"
                      onClick={() => navigate(`/stok/kartlar?kart=${selectedCardId}`)}
                    >
                      <Pencil size={15} />
                    </CButton>
                  ) : null}
                </CInputGroup>
                {suggestOpen && suggestions.length > 0 && (
                  <div
                    id="stock-entry-suggestions"
                    role="listbox"
                    className="list-group position-absolute start-0 end-0 mt-1 shadow-sm"
                    style={{ top: '100%', zIndex: 1060, maxHeight: 320, overflowY: 'auto' }}
                  >
                    {suggestions.map((card, index) => (
                      <button
                        key={card.id}
                        id={`stock-entry-suggestion-${index}`}
                        type="button"
                        role="option"
                        aria-selected={index === suggestIndex}
                        className={`list-group-item list-group-item-action py-1 px-2 d-flex justify-content-between align-items-center gap-2${index === suggestIndex ? ' active' : ''}`}
                        onMouseDown={event => event.preventDefault()}
                        onMouseEnter={() => setSuggestIndex(index)}
                        onClick={() => pushCard(card)}
                      >
                        <span className="d-flex flex-column text-start">
                          <span className="small fw-semibold">{card.name}</span>
                          <small className={`font-monospace ${index === suggestIndex ? '' : 'text-body-secondary'}`}>
                            {card.code}{cardBarcodes(card)[0] ? ` · ${cardBarcodes(card)[0]}` : ''}
                          </small>
                        </span>
                        <small className={index === suggestIndex ? '' : 'text-body-secondary'}>Mevcut: {onHand(card, warehouseId)}</small>
                      </button>
                    ))}
                  </div>
                )}
                </div>
              </CCol>
            </CRow>

            {unknown && (
              <CAlert color="warning" id="barcode-miss" className="mb-0 py-2 d-flex flex-wrap align-items-center justify-content-between gap-2">
                <span className="small fw-semibold">Barkod bulunamadı: <span className="font-monospace">{unknown}</span></span>
                <div className="d-flex gap-2">
                  <CButton type="button" size="sm" color="primary" onClick={() => setPicker('bind')}>Mevcut Ürüne Bağla</CButton>
                  <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={openNewCard}>Yeni Kart Aç</CButton>
                </div>
              </CAlert>
            )}

            <div className="d-flex flex-wrap align-items-center justify-content-between gap-2">
              <span className="small fw-semibold">Satırlar</span>
              <div className="d-flex flex-wrap gap-2">
                <CButton
                  id="stock-entry-excel-template"
                  type="button"
                  size="sm"
                  color="light"
                  className="tasko-btn-outline"
                  onClick={() => downloadStockEntryExcelTemplate().catch(reason => setError(errorText(reason)))}
                >
                  <Download size={14} aria-hidden="true" />
                  <span>Taslak Excel İndir</span>
                </CButton>
                <CButton
                  id="stock-entry-excel-import"
                  type="button"
                  size="sm"
                  color="light"
                  className="tasko-btn-outline"
                  disabled={saving}
                  onClick={() => excelFileRef.current?.click()}
                >
                  <Upload size={14} aria-hidden="true" />
                  <span>Excel'den İçeri Al</span>
                </CButton>
              </div>
            </div>

            {excelInfo && (
              <CAlert id="stock-entry-excel-info" color={excelErrors.length > 0 ? 'warning' : 'success'} className="mb-0 py-2 small" dismissible onClose={() => { setExcelInfo(''); setExcelErrors([]); }}>
                <FileSpreadsheet size={14} className="me-1" aria-hidden="true" />
                {excelInfo}
                {excelErrors.length > 0 && (
                  <ul id="stock-entry-excel-errors" className="mb-0 mt-1 ps-3" style={{ maxHeight: 160, overflowY: 'auto' }}>
                    {excelErrors.map(item => <li key={item.rowNumber}>{item.message}</li>)}
                  </ul>
                )}
              </CAlert>
            )}

            <CTable id="stock-entry-lines" hover responsive className="tasko-cui-table mb-0">
              <CTableHead>
                <CTableRow>
                  <CTableHeaderCell>Ürün</CTableHeaderCell>
                  <CTableHeaderCell style={{ width: '120px' }}>Miktar</CTableHeaderCell>
                  <CTableHeaderCell style={{ width: '145px' }}>Birim Maliyet</CTableHeaderCell>
                  <CTableHeaderCell style={{ width: '200px' }}>Satır Notu</CTableHeaderCell>
                  <CTableHeaderCell className="text-end" style={{ width: '120px' }}>Toplam</CTableHeaderCell>
                  <CTableHeaderCell className="text-end" style={{ width: '48px' }}></CTableHeaderCell>
                </CTableRow>
              </CTableHead>
              <CTableBody>
                {lines.length === 0 && (
                  <CTableRow>
                    <CTableDataCell colSpan={6} className="text-center text-body-secondary py-4">
                      Ürün arayarak ekleyin veya Excel'den içeri alın.
                    </CTableDataCell>
                  </CTableRow>
                )}
                {lines.map(line => {
                  const card = cardOf(line.stockCardId);
                  const entered = Number(line.unitCost);
                  const differs = line.unitCost !== '' && line.previousCost > 0 && Math.abs(entered - line.previousCost) > 0.0001;
                  return (
                    <CTableRow key={line.key}>
                      <CTableDataCell>
                        <div className="d-flex flex-column">
                          <span className="fw-semibold">{line.name}</span>
                          <small className="text-body-secondary font-monospace">
                            {line.barcode || line.code} · Mevcut: {onHand(card, warehouseId)}
                          </small>
                        </div>
                      </CTableDataCell>
                      <CTableDataCell>
                        <CFormInput
                          aria-label="Miktar"
                          type="number"
                          size="sm"
                          min="0.0001"
                          step="0.0001"
                          value={line.quantity}
                          onChange={event => setLines(current => current.map(item => (item.key === line.key ? { ...item, quantity: event.target.value } : item)))}
                          required
                        />
                      </CTableDataCell>
                      <CTableDataCell>
                        <CFormInput
                          aria-label="Birim maliyet"
                          type="number"
                          size="sm"
                          min="0"
                          step="0.01"
                          value={line.unitCost}
                          placeholder="Otomatik"
                          title={documentType === 'ManualEntry' ? 'Boşsa kartın alış fiyatı, o da yoksa son alış maliyeti kullanılır.' : 'Boşsa 0 kabul edilir.'}
                          onChange={event => setLines(current => current.map(item => (item.key === line.key ? { ...item, unitCost: event.target.value } : item)))}
                        />
                        {differs && <small className="text-warning-emphasis d-block mt-1">Önceki: {money(line.previousCost)} TL</small>}
                      </CTableDataCell>
                      <CTableDataCell>
                        <CFormInput
                          aria-label="Satır notu"
                          size="sm"
                          maxLength={250}
                          value={line.note}
                          onChange={event => setLines(current => current.map(item => (item.key === line.key ? { ...item, note: event.target.value } : item)))}
                        />
                      </CTableDataCell>
                      <CTableDataCell className="text-end font-monospace fw-semibold">
                        {money((Number(line.quantity) || 0) * (Number(line.unitCost) || 0))}
                      </CTableDataCell>
                      <CTableDataCell className="text-end">
                        <CButton
                          type="button"
                          size="sm"
                          color="light"
                          className="tasko-btn-ghost text-danger"
                          aria-label="Satırı sil"
                          onClick={() => setLines(current => current.filter(item => item.key !== line.key))}
                        >
                          <Trash2 size={14} />
                        </CButton>
                      </CTableDataCell>
                    </CTableRow>
                  );
                })}
              </CTableBody>
            </CTable>
          </div>
        )}
        detailTab={(
          <CRow className="g-3">
            <CCol md={6}>
              <CFormLabel htmlFor="stock-entry-supplier">Tedarikçi</CFormLabel>
              <AdornedSelect
                id="stock-entry-supplier"
                value={supplierId}
                onChange={setSupplierId}
                onAdd={() => setSupplierOpen(true)}
                onBrowse={openSuppliers}
                browseLabel="Tedarikçi Seç"
              >
                <option value="">Yok</option>
                {(lookups.suppliers ?? []).map(supplier => (
                  <option key={supplier.id} value={supplier.id}>{supplier.title}</option>
                ))}
              </AdornedSelect>
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="stock-entry-note">İrsaliye No / Açıklama</CFormLabel>
              <CFormInput
                id="stock-entry-note"
                size="sm"
                value={description}
                maxLength={500}
                placeholder="İsteğe bağlı irsaliye no veya not..."
                onChange={event => setDescription(event.target.value)}
              />
            </CCol>
          </CRow>
        )}
      />

      {/* Tek dosya seçici: hem liste başlığındaki hem formdaki "Excel'den İçeri Al" bunu açar. */}
      <CFormInput
        id="stock-entry-excel-file"
        ref={excelFileRef}
        type="file"
        size="sm"
        accept=".xlsx,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
        className="d-none"
        aria-label="Excel dosyası"
        onChange={event => {
          const file = event.target.files?.[0];
          if (!file) return;
          if (viewMode !== 'form') openNewForm();
          importExcel(file);
        }}
      />

      {overlays}
    </>
  );
}
