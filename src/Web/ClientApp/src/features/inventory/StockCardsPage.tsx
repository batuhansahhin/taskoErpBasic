import { type FormEvent, type ReactNode, useEffect, useState } from 'react';
import { isString, oneOf, usePreference } from '../../shared/storage/preferences';
import { useNavigate, useSearchParams } from 'react-router-dom';
import {
  CAlert,
  CBadge,
  CButton,
  CCard,
  CCardBody,
  CCol,
  CFormCheck,
  CFormInput,
  CFormLabel,
  CFormSelect,
  CFormSwitch,
  CFormTextarea,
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
  Boxes,
  ClipboardList,
  Copy,
  Eye,
  FileSpreadsheet,
  FileText,
  Layers,
  List,
  Package,
  Pencil,
  Percent,
  Plus,
  Tag,
  Trash2,
  X,
} from 'lucide-react';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import { panelPath } from '../../app/surfaces';
import { AdornedSelect, InsetIconButton } from '../../shared/components/AdornedSelect';
import { EntityLookupModal, type LookupColumn, categoryLookupColumns, partyLookupColumns, productLookupColumns } from '../../shared/components/EntityLookupModal';
import {
  type ErpActiveFilterChip,
  type ErpFormExtraAction,
  ErpFormShell,
  type ErpFormTab,
  type ErpListColumn,
  ErpListView,
  ErpStatusBadge,
} from '../../shared/components/coreui';
import { errorText } from '../../shared/api/httpClient';
import {
  type StockCardComponentDto,
  type StockCardDetailDto,
  type StockCardFormCategory,
  type StockCardListItem,
  type StockCardType,
  type SupplierLookupItem,
  type Warehouse,
  addProductImage,
  createStockCard,
  getStockCard,
  getStockCardForm,
  listStockCards,
  listSuppliers,
  listWarehouses,
  setProductCover,
  updateStockCard,
} from './api/inventoryApi';

const cardTypeLabels: Record<StockCardType, string> = {
  Commercial: 'Ticari mal',
  RawMaterial: 'Hammadde',
  SemiFinished: 'Yarı mamul',
  Finished: 'Mamul',
  Service: 'Hizmet',
};

const documentLabels: Record<string, string> = {
  ManualEntry: 'Mal Girişi',
  OpeningEntry: 'Devir',
  OtherIn: 'Diğer Giriş',
  ReturnIn: 'İade',
  ManualOut: 'Manuel Çıkış',
  InternalConsumption: 'İşletme İçi Sarf',
  OtherOut: 'Diğer Çıkış',
  WasteOut: 'Fire',
  CountDiff: 'Sayım',
  Transfer: 'Depo Transferi',
  MarketplaceSale: 'Pazaryeri Kargo',
  B2BSale: 'Bayi Satışı',
};

const vatRates = ['1', '10', '20'];
const commonUnits = ['AD', 'KG', 'GR', 'LT', 'MT', 'PK', 'KT', 'KL'];

type CardTab = 'general' | 'stock' | 'prices' | 'variants' | 'rates';
type EditorMode = 'view' | 'edit';

const cardTabs: { id: CardTab; label: string; icon: typeof FileText }[] = [
  { id: 'general', label: 'Genel Bilgiler', icon: FileText },
  { id: 'stock', label: 'Stok & Miktar Özeti', icon: Boxes },
  { id: 'prices', label: 'Fiyatlar', icon: Tag },
  { id: 'variants', label: 'Varyant & Setler', icon: Layers },
  { id: 'rates', label: 'Oranlar', icon: Percent },
];

type StockCardDraft = {
  categoryId: string;
  name: string;
  barcode: string;
  extraBarcode: string;
  extraBarcodes: string[];
  parentProductId: string;
  color: string;
  size: string;
  isBundle: boolean;
  components: StockCardComponentDto[];
  componentId: string;
  componentQty: string;
  cardType: StockCardType;
  unitCode: string;
  canPurchase: boolean;
  canSell: boolean;
  purchaseVatRate: string;
  salesVatRate: string;
  criticalStockLevel: string;
  maxStockLevel: string;
  description: string;
  purchasePrice: string;
  storePrice: string;
  webPrice: string;
  purchaseDiscountRate: string;
  salesDiscountRate: string;
  preferredSupplierId: string;
  supplierProductCode: string;
  isActive: boolean;
  slug: string;
  slugTouched: boolean;
  webDescription: string;
  isPublishedOnB2C: boolean;
  imageUrl: string;
  imageCover: boolean;
  packagingCost: number;
  commissionRate: number;
  openingWarehouseId: string;
  openingQuantity: string;
};

const warehouseLookupColumns: LookupColumn<Warehouse>[] = [
  { key: 'code', title: 'Depo Kodu', value: row => row.code },
  { key: 'name', title: 'Depo Adı', value: row => row.name },
];

type CardPicker = 'parent' | 'component' | 'warehouse' | null;

function slugify(value: string) {
  const map: Record<string, string> = { ç: 'c', ğ: 'g', ı: 'i', ö: 'o', ş: 's', ü: 'u', î: 'i', â: 'a', û: 'u' };
  return String(value || '')
    .toLocaleLowerCase('tr-TR')
    .replace(/[çğıöşüîâû]/g, letter => map[letter] || letter)
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
    .slice(0, 150);
}

function money(value: number | string | null | undefined) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

function qty(value: number | string | null | undefined) {
  return Number(value || 0).toLocaleString('tr-TR', { maximumFractionDigits: 4 });
}

function normalizeVat(value: number | undefined | null, fallback = '20'): string {
  const n = Number(value);
  return [1, 10, 20].includes(n) ? String(n) : fallback;
}

function blankDraft(category?: StockCardFormCategory): StockCardDraft {
  const defaultVat = normalizeVat(category?.defaultVatRate, '20');
  const purchaseVat = normalizeVat(category?.purchaseVatRate, defaultVat);
  const salesVat = normalizeVat(category?.salesVatRate, defaultVat);
  return {
    categoryId: String(category?.id ?? ''),
    name: '',
    barcode: '',
    extraBarcode: '',
    extraBarcodes: [],
    parentProductId: '',
    color: '',
    size: '',
    isBundle: false,
    components: [],
    componentId: '',
    componentQty: '1',
    cardType: category?.cardType ?? 'Commercial',
    unitCode: category?.unitCode ?? 'AD',
    canPurchase: category?.canPurchase ?? true,
    canSell: category?.canSell ?? true,
    purchaseVatRate: purchaseVat,
    salesVatRate: salesVat,
    criticalStockLevel: '3',
    maxStockLevel: '',
    description: '',
    purchasePrice: '0',
    storePrice: '0',
    webPrice: '0',
    purchaseDiscountRate: '0',
    salesDiscountRate: '0',
    preferredSupplierId: '',
    supplierProductCode: '',
    isActive: true,
    slug: '',
    slugTouched: false,
    webDescription: '',
    isPublishedOnB2C: false,
    imageUrl: '',
    imageCover: false,
    packagingCost: category?.defaultPackagingCost ?? 0,
    commissionRate: category?.defaultCommissionRate ?? 0,
    openingWarehouseId: '',
    openingQuantity: '',
  };
}

function draftFromDetail(detail: StockCardDetailDto): StockCardDraft {
  const fallbackVat = normalizeVat(detail.vatRate, '20');
  return {
    categoryId: String(detail.categoryId),
    name: detail.name,
    barcode: detail.barcode ?? '',
    extraBarcode: '',
    extraBarcodes: detail.extraBarcodes ?? [],
    parentProductId: detail.parentProductId ? String(detail.parentProductId) : '',
    color: detail.color ?? '',
    size: detail.size ?? '',
    isBundle: detail.isBundle,
    components: (detail.components ?? []).map(item => ({ stockCardId: item.stockCardId, quantity: item.quantity })),
    componentId: '',
    componentQty: '1',
    cardType: detail.cardType,
    unitCode: detail.unitCode,
    canPurchase: detail.canPurchase,
    canSell: detail.canSell,
    purchaseVatRate: normalizeVat(detail.purchaseVatRate, fallbackVat),
    salesVatRate: normalizeVat(detail.salesVatRate, fallbackVat),
    criticalStockLevel: String(detail.criticalStockLevel ?? 3),
    maxStockLevel: detail.maxStockLevel !== null && detail.maxStockLevel !== undefined ? String(detail.maxStockLevel) : '',
    description: detail.description ?? '',
    purchasePrice: String(detail.purchasePrice ?? 0),
    storePrice: String(detail.storePrice ?? 0),
    webPrice: String(detail.webPrice ?? 0),
    purchaseDiscountRate: String(detail.purchaseDiscountRate ?? 0),
    salesDiscountRate: String(detail.salesDiscountRate ?? 0),
    preferredSupplierId: detail.preferredSupplierId ? String(detail.preferredSupplierId) : '',
    supplierProductCode: detail.supplierProductCode ?? '',
    isActive: detail.isActive,
    slug: detail.slug ?? '',
    slugTouched: Boolean(detail.slug),
    webDescription: detail.webDescription ?? '',
    isPublishedOnB2C: Boolean(detail.isPublishedOnB2C),
    imageUrl: '',
    imageCover: false,
    packagingCost: detail.defaultPackagingCost ?? 0,
    commissionRate: detail.defaultCommissionRate ?? 0,
    openingWarehouseId: '',
    openingQuantity: '',
  };
}

function ReadField({ label, value }: { label: string; value: string | number | null | undefined }) {
  const text = value !== null && value !== undefined && String(value).trim() !== '' ? String(value) : '—';
  return (
    <div className="tasko-read-field">
      <span className="read-label">{label}</span>
      <span className="read-value">{text}</span>
    </div>
  );
}

function SectionHead({
  title,
  mode,
  isNew,
  onEdit,
  onCancelEdit,
}: {
  title: string;
  mode: EditorMode;
  isNew: boolean;
  onEdit: () => void;
  onCancelEdit: () => void;
}) {
  return (
    <div className="tasko-section-head">
      <h3 className="mb-0">{title}</h3>
      {!isNew && mode === 'view' && (
        <CButton
          type="button"
          size="sm"
          color="light"
          className="tasko-edit-pencil-btn"
          title="Değiştir"
          onClick={onEdit}
        >
          <Pencil size={13} aria-hidden="true" />
          <span>Değiştir</span>
        </CButton>
      )}
      {!isNew && mode === 'edit' && (
        <CButton
          type="button"
          size="sm"
          color="light"
          className="tasko-btn-outline"
          onClick={onCancelEdit}
        >
          İncele Modu
        </CButton>
      )}
    </div>
  );
}

const isCardStatusFilter = oneOf<'all' | 'active' | 'passive'>('all', 'active', 'passive');

/** Listeden açılan popup ile seçilen alan: seçim select box yerine arama penceresinden yapılır. */
function PickerField({ id, value, placeholder, browseLabel, onBrowse, onClear }: {
  id: string;
  value: string;
  placeholder: string;
  browseLabel: string;
  onBrowse: () => void;
  onClear?: () => void;
}) {
  return (
    <CInputGroup size="sm" className="inset-control">
      <InsetIconButton id={`${id}-browse`} label={browseLabel} onClick={onBrowse}>
        <List size={15} aria-hidden="true" />
      </InsetIconButton>
      {onClear && (
        <InsetIconButton id={`${id}-clear`} label="Temizle" onClick={onClear}>
          <X size={15} aria-hidden="true" />
        </InsetIconButton>
      )}
      <CFormInput
        id={id}
        readOnly
        value={value}
        placeholder={placeholder}
        style={{ cursor: 'pointer' }}
        onClick={onBrowse}
        onKeyDown={event => {
          if (event.key === 'Enter' || event.key === ' ') {
            event.preventDefault();
            onBrowse();
          }
        }}
      />
    </CInputGroup>
  );
}

export function StockCardsPage() {
  const { formDisplayMode } = useUiPreferences();
  const navigate = useNavigate();
  const [categories, setCategories] = useState<StockCardFormCategory[]>([]);
  const [rows, setRows] = useState<StockCardListItem[]>([]);
  const [suppliers, setSuppliers] = useState<SupplierLookupItem[]>([]);
  const [filter, setFilter] = useState('');
  const [categoryFilter, setCategoryFilter] = usePreference('filters.stockCards.category', '', isString);
  const [statusFilter, setStatusFilter] = usePreference<'all' | 'active' | 'passive'>('filters.stockCards.status', 'all', isCardStatusFilter);
  const [editor, setEditor] = useState<'new' | number | null>(null);
  const [mode, setMode] = useState<EditorMode>('view');
  const [detail, setDetail] = useState<StockCardDetailDto | null>(null);
  const [draft, setDraft] = useState<StockCardDraft>(blankDraft());
  const [tab, setTab] = useState<CardTab>('general');
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);
  const [categoryLookup, setCategoryLookup] = useState(false);
  const [supplierLookup, setSupplierLookup] = useState(false);
  const [picker, setPicker] = useState<CardPicker>(null);
  const [warehouses, setWarehouses] = useState<Warehouse[]>([]);
  const [searchParams] = useSearchParams();

  const load = async () => {
    const [form, list, supplierList, warehouseList] = await Promise.all([
      getStockCardForm(),
      listStockCards(),
      listSuppliers(),
      // Depo listesini görmeyen rol için açılış stoğu alanı boş kalır; ekranın geri kalanı açılır.
      listWarehouses().catch(() => [] as Warehouse[]),
    ]);
    setCategories(form.categories);
    setRows(list);
    setSuppliers(supplierList);
    setWarehouses(warehouseList);
    return { categories: form.categories, list };
  };

  useEffect(() => {
    load()
      .then(async loaded => {
        const ara = searchParams.get('ara');
        if (ara) setFilter(ara);
        if (searchParams.get('yeni') === '1') {
          const next = loaded.categories.find(item => item.code === '000') ?? loaded.categories[0];
          const created = blankDraft(next);
          created.name = searchParams.get('ad') || '';
          created.barcode = searchParams.get('barkod') || '';
          setDraft(created);
          setDetail(null);
          setEditor('new');
          setMode('edit');
          setTab('general');
        }
        const kart = searchParams.get('kart');
        if (kart) {
          const card = await getStockCard(Number(kart));
          setDetail(card);
          setDraft(draftFromDetail(card));
          setEditor(card.id);
          setMode('view');
          setTab('general');
        }
      })
      .catch(reason => setError(errorText(reason)));
  }, [searchParams]);

  const category = categories.find(item => String(item.id) === draft.categoryId);
  const parentOptions = rows.filter(row => !row.parentProductId && !row.isBundle && row.id !== editor);
  const componentOptions = rows.filter(row => !row.isBundle && row.id !== editor);
  const cardLabel = (id: string) => {
    const row = rows.find(item => String(item.id) === id);
    return row ? `${row.code} — ${row.name}` : '';
  };
  const warehouseLabel = (id: string) => {
    const row = warehouses.find(item => String(item.id) === id);
    return row ? `${row.code} — ${row.name}` : '';
  };
  const tracksOpeningStock = draft.cardType !== 'Service' && !draft.isBundle;
  // Açılış deposu seçilmezse ilk depo (Merkez Depo) ön değerdir.
  const openingWarehouseId = draft.openingWarehouseId || String(warehouses[0]?.id ?? '');

  const visibleRows = rows.filter(row => {
    if (categoryFilter && row.categoryCode !== categoryFilter) return false;
    if (statusFilter === 'active' && !row.isActive) return false;
    if (statusFilter === 'passive' && row.isActive) return false;
    const q = filter.trim().toLocaleLowerCase('tr-TR');
    if (!q) return true;
    return [row.code, row.name, row.barcode, row.categoryCode].filter(Boolean).join(' ').toLocaleLowerCase('tr-TR').includes(q);
  });

  const openNew = () => {
    const next = categories.find(item => item.code === '000') ?? categories[0];
    setDraft(blankDraft(next));
    setDetail(null);
    setEditor('new');
    setMode('edit');
    setTab('general');
    setError('');
    setMessage('');
  };

  const openCard = async (row: StockCardListItem, nextMode: EditorMode = 'view') => {
    setError('');
    setMessage('');
    try {
      const card = await getStockCard(row.id);
      setDetail(card);
      setDraft(draftFromDetail(card));
      setEditor(row.id);
      setMode(nextMode);
      setTab('general');
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const copyCard = async (row: StockCardListItem) => {
    setError('');
    setMessage('');
    try {
      const card = await getStockCard(row.id);
      const copied = draftFromDetail(card);
      copied.name = `${card.name} (Kopya)`;
      copied.barcode = '';
      copied.extraBarcodes = [];
      copied.slug = slugify(copied.name);
      copied.slugTouched = false;
      copied.isActive = true;
      setDetail(null);
      setDraft(copied);
      setEditor('new');
      setMode('edit');
      setTab('general');
      setMessage('Kopya kart formu oluşturuldu; kaydedince yeni kod atanır.');
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const deactivateCard = async (row: StockCardListItem) => {
    if (!window.confirm(`${row.code} — ${row.name} kartını pasife almak istiyor musunuz?`)) return;
    setError('');
    setMessage('');
    try {
      const card = await getStockCard(row.id);
      const d = draftFromDetail(card);
      await updateStockCard(row.id, {
        name: d.name,
        barcode: d.barcode,
        extraBarcodes: d.extraBarcodes,
        parentProductId: d.parentProductId ? Number(d.parentProductId) : null,
        color: d.color,
        size: d.size,
        isBundle: d.isBundle,
        components: d.isBundle ? d.components : [],
        cardType: d.cardType,
        unitCode: d.unitCode,
        canPurchase: d.canPurchase,
        canSell: d.canSell,
        purchaseVatRate: Number(d.purchaseVatRate),
        salesVatRate: Number(d.salesVatRate),
        criticalStockLevel: Number(d.criticalStockLevel || 0),
        maxStockLevel: d.maxStockLevel.trim() === '' ? null : Number(d.maxStockLevel),
        description: d.description.trim() || null,
        purchasePrice: Number(d.purchasePrice || 0),
        storePrice: Number(d.storePrice || 0),
        webPrice: Number(d.webPrice || 0),
        purchaseDiscountRate: Number(d.purchaseDiscountRate || 0),
        salesDiscountRate: Number(d.salesDiscountRate || 0),
        preferredSupplierId: d.preferredSupplierId ? Number(d.preferredSupplierId) : null,
        supplierProductCode: d.supplierProductCode,
        isActive: false,
        slug: d.slug,
        webDescription: d.webDescription,
        isPublishedOnB2C: false,
      });
      await load();
      setMessage(`${row.code} pasife alındı.`);
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const changeCategory = (categoryId: string) => {
    // Kayıtlı kartta yalnız kategori değişir; kart tipi, birim ve KDV kartta kalır (stok kodu da korunur).
    if (editor !== 'new') {
      setDraft(current => ({ ...current, categoryId }));
      return;
    }
    const next = categories.find(item => String(item.id) === categoryId);
    setDraft(current => ({
      ...blankDraft(next),
      categoryId,
      name: current.name,
      barcode: current.barcode,
      extraBarcodes: current.extraBarcodes,
      parentProductId: current.parentProductId,
      color: current.color,
      size: current.size,
      isBundle: current.isBundle,
      components: current.components,
      criticalStockLevel: current.criticalStockLevel,
      maxStockLevel: current.maxStockLevel,
      description: current.description,
      purchasePrice: current.purchasePrice,
      storePrice: current.storePrice,
      webPrice: current.webPrice,
      purchaseDiscountRate: current.purchaseDiscountRate,
      salesDiscountRate: current.salesDiscountRate,
      preferredSupplierId: current.preferredSupplierId,
      supplierProductCode: current.supplierProductCode,
      slug: current.slug,
      slugTouched: current.slugTouched,
      webDescription: current.webDescription,
      isPublishedOnB2C: current.isPublishedOnB2C,
    }));
  };

  const addExtraBarcode = () => {
    const barcode = draft.extraBarcode.trim();
    if (!barcode) return;
    setDraft(current => ({
      ...current,
      extraBarcodes: current.extraBarcodes.includes(barcode) ? current.extraBarcodes : [...current.extraBarcodes, barcode],
      extraBarcode: '',
    }));
  };

  const addComponent = () => {
    const stockCardId = Number(draft.componentId);
    const quantity = Number(draft.componentQty);
    if (!(stockCardId > 0) || !(quantity > 0)) {
      setError('Reçete kalemi ve miktar girin.');
      return;
    }
    setError('');
    setDraft(current => ({
      ...current,
      components: [
        ...current.components.filter(item => item.stockCardId !== stockCardId),
        { stockCardId, quantity },
      ],
      componentId: '',
      componentQty: '1',
    }));
  };

  const payload = () => ({
    categoryId: Number(draft.categoryId),
    name: draft.name,
    barcode: draft.barcode,
    extraBarcodes: draft.extraBarcodes,
    parentProductId: draft.parentProductId ? Number(draft.parentProductId) : null,
    color: draft.color,
    size: draft.size,
    isBundle: draft.isBundle,
    components: draft.isBundle ? draft.components : [],
    cardType: draft.cardType,
    unitCode: draft.unitCode.trim().toUpperCase() || 'AD',
    canPurchase: draft.canPurchase,
    canSell: draft.canSell,
    purchaseVatRate: Number(draft.purchaseVatRate),
    salesVatRate: Number(draft.salesVatRate),
    criticalStockLevel: Number(draft.criticalStockLevel || 0),
    maxStockLevel: draft.maxStockLevel.trim() === '' ? null : Number(draft.maxStockLevel),
    description: draft.description.trim() || null,
    purchasePrice: Number(draft.purchasePrice || 0),
    storePrice: Number(draft.storePrice || 0),
    webPrice: Number(draft.webPrice || 0),
    purchaseDiscountRate: Number(draft.purchaseDiscountRate || 0),
    salesDiscountRate: Number(draft.salesDiscountRate || 0),
    preferredSupplierId: draft.preferredSupplierId ? Number(draft.preferredSupplierId) : null,
    supplierProductCode: draft.supplierProductCode,
    isActive: draft.isActive,
    slug: draft.slug,
    webDescription: draft.webDescription,
    isPublishedOnB2C: draft.isPublishedOnB2C,
  });

  const save = async (event: FormEvent | null, advance = false) => {
    event?.preventDefault();
    setSaving(true);
    setError('');
    setMessage('');
    try {
      let cardId: number;
      if (editor === 'new') {
        const openingQuantity = tracksOpeningStock ? Number(draft.openingQuantity || 0) : 0;
        cardId = await createStockCard({
          ...payload(),
          openingWarehouseId: openingQuantity > 0 && openingWarehouseId ? Number(openingWarehouseId) : null,
          openingQuantity,
        });
      } else if (typeof editor === 'number') {
        await updateStockCard(editor, payload());
        cardId = editor;
      } else {
        return;
      }
      const loaded = await load();
      const card = await getStockCard(cardId);
      setDetail(card);
      setDraft(draftFromDetail(card));
      setRows(loaded.list);
      if (advance) {
        const index = cardTabs.findIndex(item => item.id === tab);
        setEditor(cardId);
        setMode('edit');
        setTab(cardTabs[Math.min(index + 1, cardTabs.length - 1)].id);
        setMessage('Kaydedildi. Sonraki sekmeye geçildi.');
      } else {
        setEditor(cardId);
        setMode('view');
        setMessage('Stok kartı kaydedildi.');
      }
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const refreshCard = async () => {
    if (!editor || editor === 'new') return;
    const card = await getStockCard(editor);
    setDetail(card);
    setDraft(current => ({ ...draftFromDetail(card), imageUrl: current.imageUrl, imageCover: current.imageCover }));
  };

  const uploadImage = async () => {
    if (!editor || editor === 'new') return;
    setSaving(true);
    setError('');
    try {
      const fileInput = document.querySelector<HTMLInputElement>('#stock-card-image-file');
      const file = fileInput?.files?.[0];
      if (file) {
        const body = new FormData();
        body.append('file', file);
        body.append('isCover', draft.imageCover ? 'true' : 'false');
        await addProductImage(editor, body);
      } else if (draft.imageUrl.trim()) {
        await addProductImage(editor, { imageUrl: draft.imageUrl.trim(), isCover: draft.imageCover });
      } else {
        setError('Görsel dosyası veya adresi girin.');
        return;
      }
      setDraft(current => ({ ...current, imageUrl: '' }));
      await refreshCard();
      setMessage('Görsel eklendi.');
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const makeCover = async (imageId: number) => {
    if (!editor || editor === 'new') return;
    setError('');
    try {
      await setProductCover(editor, imageId);
      await refreshCard();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  let editorView: ReactNode = null;

  if (editor !== null) {
    const isNew = editor === 'new';
    const isReadOnly = mode === 'view' && !isNew;
    const statusLabel = isNew ? 'Yeni' : (draft.isActive ? 'Aktif' : 'Pasif');
    const statusTone = isNew ? 'info' : (draft.isActive ? 'success' : 'secondary');
    const displayCode = isNew ? (category?.nextCode ?? '—') : (detail?.code ?? '—');
    const displayCategory = isNew
      ? (category ? `${category.code} — ${category.name}` : '—')
      : (detail ? `${detail.categoryCode} — ${detail.categoryName}` : '—');
    const supplierObj = suppliers.find(s => String(s.id) === draft.preferredSupplierId);
    const parentObj = rows.find(r => String(r.id) === draft.parentProductId);

    const cancelEdit = () => {
      if (detail) {
        setDraft(draftFromDetail(detail));
        setMode('view');
        setError('');
      } else {
        setEditor(null);
      }
    };

    const extraActions: ErpFormExtraAction[] = isReadOnly
      ? [{ key: 'edit', label: 'Değiştir', icon: <Pencil size={14} aria-hidden="true" />, onClick: () => setMode('edit') }]
      : [
          {
            key: 'continue',
            label: 'Kaydet ve Devam Et',
            icon: <Plus size={14} aria-hidden="true" />,
            disabled: saving,
            onClick: () => save(null, true),
          },
          ...(!isNew
            ? [{ key: 'view', label: 'İncele Modu', icon: <Eye size={14} aria-hidden="true" />, onClick: cancelEdit }]
            : []),
        ];

    const summaryStrip = (
      <CCard className="tasko-cui-card" id="stock-card-summary">
        <CCardBody className="tasko-highlight-5">
          <div className="metric-cell">
            <small>Durum</small>
            <ErpStatusBadge tone={statusTone} label={statusLabel} />
          </div>
          <div className="metric-cell">
            <small>Toplam Stok</small>
            <strong>{qty(detail?.onHand)} {draft.unitCode}</strong>
          </div>
          <div className="metric-cell">
            <small>Rezerve Stok</small>
            <strong>{qty(detail?.reservedQuantity)} {draft.unitCode}</strong>
          </div>
          <div className="metric-cell">
            <small>Kategori</small>
            <strong>{displayCategory}</strong>
          </div>
          <div className="metric-cell">
            <small>Kart Tipi</small>
            <strong>{cardTypeLabels[draft.cardType] ?? draft.cardType}</strong>
          </div>
        </CCardBody>
      </CCard>
    );

    const tabContent = (
      <div className="tasko-calm-form">
              {tab === 'general' && (
                <>
                  <SectionHead
                    title="Genel Bilgiler"
                    mode={mode}
                    isNew={isNew}
                    onEdit={() => setMode('edit')}
                    onCancelEdit={cancelEdit}
                  />
                  {isReadOnly ? (
                    <CRow className="g-3">
                      <CCol md={3}><ReadField label="Stok Kodu" value={displayCode} /></CCol>
                      <CCol md={3}><ReadField label="Kategori" value={displayCategory} /></CCol>
                      <CCol md={3}><ReadField label="Kart Tipi" value={cardTypeLabels[draft.cardType] ?? draft.cardType} /></CCol>
                      <CCol md={3}><ReadField label="Durum" value={draft.isActive ? 'Aktif' : 'Pasif'} /></CCol>

                      <CCol md={6}><ReadField label="Ürün Adı" value={draft.name} /></CCol>
                      <CCol md={3}><ReadField label="Temel Birim" value={draft.unitCode} /></CCol>
                      <CCol md={3}><ReadField label="Ana Barkod" value={draft.barcode} /></CCol>

                      <CCol md={3}><ReadField label="Alış KDV" value={`%${draft.purchaseVatRate}`} /></CCol>
                      <CCol md={3}><ReadField label="Satış KDV" value={`%${draft.salesVatRate}`} /></CCol>
                      <CCol md={3}><ReadField label="Satınalınabilir" value={draft.canPurchase ? 'Evet' : 'Hayır'} /></CCol>
                      <CCol md={3}><ReadField label="Satılabilir" value={draft.canSell ? 'Evet' : 'Hayır'} /></CCol>

                      <CCol md={6}><ReadField label="Tercih Edilen Tedarikçi" value={supplierObj ? `${supplierObj.code} — ${supplierObj.name}` : '—'} /></CCol>
                      <CCol md={3}><ReadField label="Tedarikçi Ürün Kodu" value={draft.supplierProductCode} /></CCol>
                      <CCol md={3}><ReadField label="Ek Barkodlar" value={draft.extraBarcodes.length ? draft.extraBarcodes.join(', ') : '—'} /></CCol>

                      <CCol xs={12}><ReadField label="Açıklama" value={draft.description} /></CCol>
                    </CRow>
                  ) : (
                    <div id="stock-card-form">
                      <div className="tasko-form-section">
                        <div className="tasko-form-section-title">Temel Bilgiler</div>
                        <CRow className="g-3">
                          <CCol md={4}>
                            <CFormLabel htmlFor="stock-card-code">Kod</CFormLabel>
                            <CFormInput size="sm" id="stock-card-code" value={displayCode} readOnly />
                          </CCol>
                          <CCol md={4}>
                            <CFormLabel htmlFor="stock-card-category">Kategori</CFormLabel>
                            <AdornedSelect
                              id="stock-card-category"
                              value={draft.categoryId}
                              required
                              onChange={changeCategory}
                              onBrowse={() => setCategoryLookup(true)}
                              browseLabel="Kategori Seç"
                            >
                              {categories.map(item => <option key={item.id} value={item.id}>{item.title}</option>)}
                            </AdornedSelect>
                            {categoryLookup && (
                              <EntityLookupModal
                                title="Kategori Seçiniz"
                                dialogId="stock-card-category-picker"
                                rows={categories}
                                columns={categoryLookupColumns}
                                rowKey={row => row.id}
                                searchText={row => [row.code, row.name, row.title].filter(Boolean).join(' ')}
                                onClose={() => setCategoryLookup(false)}
                                onConfirm={row => { changeCategory(String(row.id)); setCategoryLookup(false); }}
                              />
                            )}
                          </CCol>
                          <CCol md={4}>
                            <CFormLabel htmlFor="stock-card-type">Kart Tipi</CFormLabel>
                            <CFormSelect size="sm"
                              id="stock-card-type"
                              value={draft.cardType}
                              disabled={Boolean(detail?.cardTypeLocked)}
                              onChange={event => setDraft(current => ({ ...current, cardType: event.target.value as StockCardType }))}
                            >
                              {Object.entries(cardTypeLabels).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
                            </CFormSelect>
                          </CCol>

                          {detail?.cardTypeLocked && (
                            <CCol xs={12}>
                              <CAlert color="info" className="py-1 px-2 mb-0 small">
                                Hareket görmüş kartın tipi kilitli.
                              </CAlert>
                            </CCol>
                          )}

                          <CCol md={8}>
                            <CFormLabel htmlFor="stock-card-name">Ürün Adı</CFormLabel>
                            <CFormInput size="sm"
                              id="stock-card-name"
                              value={draft.name}
                              maxLength={200}
                              required
                              onChange={event => setDraft(current => ({
                                ...current,
                                name: event.target.value,
                                slug: current.slugTouched ? current.slug : slugify(event.target.value),
                              }))}
                            />
                          </CCol>
                          <CCol md={4}>
                            <CFormLabel htmlFor="stock-card-unit">Temel Birim</CFormLabel>
                            <CFormSelect size="sm"
                              id="stock-card-unit"
                              value={commonUnits.includes(draft.unitCode) ? draft.unitCode : 'AD'}
                              onChange={event => setDraft(current => ({ ...current, unitCode: event.target.value }))}
                            >
                              {commonUnits.map(unit => <option key={unit} value={unit}>{unit}</option>)}
                            </CFormSelect>
                          </CCol>

                          <CCol md={4}>
                            <CFormLabel htmlFor="stock-card-barcode">Ana Barkod</CFormLabel>
                            <CFormInput size="sm"
                              id="stock-card-barcode"
                              value={draft.barcode}
                              maxLength={32}
                              onChange={event => setDraft(current => ({ ...current, barcode: event.target.value }))}
                            />
                          </CCol>
                          <CCol md={4}>
                            <CFormLabel htmlFor="stock-card-supplier-code">Tedarikçi Kodu</CFormLabel>
                            <CFormInput size="sm"
                              id="stock-card-supplier-code"
                              value={draft.supplierProductCode}
                              maxLength={64}
                              placeholder="Opsiyonel"
                              onChange={event => setDraft(current => ({ ...current, supplierProductCode: event.target.value }))}
                            />
                          </CCol>
                          <CCol md={4}>
                            <CFormLabel htmlFor="stock-card-extra-barcode">Ek Barkod</CFormLabel>
                            <CInputGroup>
                              <CFormInput size="sm"
                                id="stock-card-extra-barcode"
                                value={draft.extraBarcode}
                                maxLength={32}
                                placeholder="Barkod"
                                onChange={event => setDraft(current => ({ ...current, extraBarcode: event.target.value }))}
                              />
                              <CButton id="stock-card-extra-add" type="button" color="light" className="tasko-btn-outline" onClick={addExtraBarcode}>
                                Ekle
                              </CButton>
                            </CInputGroup>
                            {draft.extraBarcodes.length > 0 && (
                              <div id="stock-card-extra-list" className="d-flex flex-wrap gap-1 mt-2">
                                {draft.extraBarcodes.map(barcode => (
                                  <CBadge key={barcode} color="light" textColor="dark" className="border d-inline-flex align-items-center gap-1 py-1 px-2">
                                    <span className="font-monospace">{barcode}</span>
                                    <button
                                      type="button"
                                      className="btn-close"
                                      style={{ fontSize: '0.55rem' }}
                                      aria-label="Barkodu sil"
                                      onClick={() => setDraft(current => ({ ...current, extraBarcodes: current.extraBarcodes.filter(item => item !== barcode) }))}
                                    />
                                  </CBadge>
                                ))}
                              </div>
                            )}
                          </CCol>
                        </CRow>
                      </div>

                      <div className="tasko-form-section">
                        <div className="tasko-form-section-title">Vergi ve Tedarik</div>
                        <CRow className="g-3">
                          <CCol md={4}>
                            <CFormLabel htmlFor="stock-card-purchase-vat">Alış KDV</CFormLabel>
                            <CFormSelect size="sm"
                              id="stock-card-purchase-vat"
                              value={draft.purchaseVatRate}
                              onChange={event => setDraft(current => ({ ...current, purchaseVatRate: event.target.value }))}
                            >
                              {vatRates.map(rate => <option key={rate} value={rate}>%{rate}</option>)}
                            </CFormSelect>
                          </CCol>
                          <CCol md={4}>
                            <CFormLabel htmlFor="stock-card-sales-vat">Satış KDV</CFormLabel>
                            <CFormSelect size="sm"
                              id="stock-card-sales-vat"
                              value={draft.salesVatRate}
                              onChange={event => setDraft(current => ({ ...current, salesVatRate: event.target.value }))}
                            >
                              {vatRates.map(rate => <option key={rate} value={rate}>%{rate}</option>)}
                            </CFormSelect>
                          </CCol>
                          <CCol md={4}>
                            <CFormLabel htmlFor="stock-card-supplier">Tercih Edilen Tedarikçi</CFormLabel>
                            <AdornedSelect
                              id="stock-card-supplier"
                              value={draft.preferredSupplierId}
                              onChange={value => setDraft(current => ({ ...current, preferredSupplierId: value }))}
                              onBrowse={() => setSupplierLookup(true)}
                              browseLabel="Tedarikçi Seç"
                            >
                              <option value="">Yok</option>
                              {suppliers.map(supplier => <option key={supplier.id} value={supplier.id}>{supplier.code} — {supplier.name}</option>)}
                            </AdornedSelect>
                            {supplierLookup && (
                              <EntityLookupModal
                                title="Tedarikçi Seçiniz"
                                dialogId="stock-card-supplier-picker"
                                rows={suppliers.map(row => ({ ...row, phone: null, balance: null }))}
                                columns={partyLookupColumns}
                                rowKey={row => row.id}
                                searchText={row => [row.code, row.name].filter(Boolean).join(' ')}
                                onClose={() => setSupplierLookup(false)}
                                onConfirm={row => { setDraft(current => ({ ...current, preferredSupplierId: String(row.id) })); setSupplierLookup(false); }}
                              />
                            )}
                          </CCol>
                        </CRow>
                      </div>

                      <div className="tasko-form-section">
                        <div className="tasko-form-section-title">Durum ve Açıklama</div>
                        <div className="tasko-switch-row">
                          <CFormSwitch
                            id="stock-card-can-purchase"
                            label="Alınabilir"
                            checked={draft.canPurchase}
                            onChange={event => setDraft(current => ({ ...current, canPurchase: event.target.checked }))}
                          />
                          <CFormSwitch
                            id="stock-card-can-sell"
                            label="Satılabilir"
                            checked={draft.canSell}
                            onChange={event => setDraft(current => ({ ...current, canSell: event.target.checked }))}
                          />
                          {!isNew && (
                            <CFormSwitch
                              id="stock-card-active"
                              label="Aktif"
                              checked={draft.isActive}
                              onChange={event => setDraft(current => ({ ...current, isActive: event.target.checked }))}
                            />
                          )}
                        </div>
                        <div>
                          <CFormLabel htmlFor="stock-card-description">Açıklama</CFormLabel>
                          <CFormTextarea
                            id="stock-card-description"
                            rows={3}
                            maxLength={500}
                            placeholder="Ürün hakkında kısa not veya açıklama..."
                            value={draft.description}
                            onChange={event => setDraft(current => ({ ...current, description: event.target.value }))}
                          />
                        </div>
                      </div>
                    </div>
                  )}
                </>
              )}

              {picker === 'warehouse' && (
                <EntityLookupModal
                  title="Depo Seçiniz"
                  dialogId="stock-card-warehouse-picker"
                  rows={warehouses}
                  columns={warehouseLookupColumns}
                  rowKey={row => row.id}
                  searchText={row => `${row.code} ${row.name}`}
                  onClose={() => setPicker(null)}
                  onConfirm={row => { setDraft(current => ({ ...current, openingWarehouseId: String(row.id) })); setPicker(null); }}
                />
              )}
              {(picker === 'parent' || picker === 'component') && (
                <EntityLookupModal
                  title={picker === 'parent' ? 'Ana Ürün Seçiniz' : 'Set Kalemi Seçiniz'}
                  dialogId="stock-card-product-picker"
                  rows={picker === 'parent' ? parentOptions : componentOptions}
                  columns={productLookupColumns}
                  rowKey={row => row.id}
                  searchText={row => [row.code, row.name, row.barcode].filter(Boolean).join(' ')}
                  onClose={() => setPicker(null)}
                  onConfirm={row => {
                    const id = String(row.id);
                    setDraft(current => (picker === 'parent'
                      ? { ...current, parentProductId: id, isBundle: false }
                      : { ...current, componentId: id }));
                    setPicker(null);
                  }}
                />
              )}

              {tab === 'stock' && (
                <div className="d-flex flex-column gap-3">
                  <SectionHead
                    title="Stok & Miktar Özeti"
                    mode={mode}
                    isNew={isNew}
                    onEdit={() => setMode('edit')}
                    onCancelEdit={cancelEdit}
                  />

                  {draft.cardType === 'Service' ? (
                    <CAlert color="info" className="mb-0 py-2 small">
                      Hizmet kartı stok ve maliyet tutmaz; stok fişine eklenmez, satışta stok bakiyesi oluşmaz.
                    </CAlert>
                  ) : isReadOnly ? (
                    <CRow className="g-3">
                      <CCol md={3}><ReadField label="Minimum / Kritik Stok" value={`${qty(draft.criticalStockLevel)} ${draft.unitCode}`} /></CCol>
                      <CCol md={3}><ReadField label="Maksimum Stok" value={draft.maxStockLevel ? `${qty(draft.maxStockLevel)} ${draft.unitCode}` : 'Sınırsız'} /></CCol>
                      <CCol md={3}><ReadField label="Toplam Eldeki" value={`${qty(detail?.onHand)} ${draft.unitCode}`} /></CCol>
                      <CCol md={3}><ReadField label="Ortalama Birim Maliyet" value={`${money(detail?.unitCost)} TL`} /></CCol>
                    </CRow>
                  ) : (
                    <div id="stock-card-levels">
                      <CRow className="g-2">
                        <CCol md={3}>
                          <CFormLabel htmlFor="stock-card-critical">Min / Kritik Stok</CFormLabel>
                          <CFormInput
                            size="sm"
                            id="stock-card-critical"
                            type="number"
                            min="0"
                            step="0.0001"
                            value={draft.criticalStockLevel}
                            onChange={event => setDraft(current => ({ ...current, criticalStockLevel: event.target.value }))}
                          />
                        </CCol>
                        <CCol md={3}>
                          <CFormLabel htmlFor="stock-card-max-stock">Maksimum Stok</CFormLabel>
                          <CFormInput
                            size="sm"
                            id="stock-card-max-stock"
                            type="number"
                            min="0"
                            step="0.0001"
                            placeholder="Sınırsız"
                            value={draft.maxStockLevel}
                            onChange={event => setDraft(current => ({ ...current, maxStockLevel: event.target.value }))}
                          />
                        </CCol>
                      </CRow>
                    </div>
                  )}

                  {isNew ? (
                    tracksOpeningStock ? (
                      <div id="stock-card-opening">
                        <h4 className="h6 fw-semibold mb-2">Açılış Stoğu</h4>
                        <CRow className="g-2">
                          <CCol md={6}>
                            <CFormLabel htmlFor="stock-card-opening-warehouse">Depo</CFormLabel>
                            <PickerField
                              id="stock-card-opening-warehouse"
                              value={warehouseLabel(openingWarehouseId)}
                              placeholder="Depo seçin"
                              browseLabel="Depo Seç"
                              onBrowse={() => setPicker('warehouse')}
                            />
                          </CCol>
                          <CCol md={3}>
                            <CFormLabel htmlFor="stock-card-opening-qty">Miktar ({draft.unitCode || 'AD'})</CFormLabel>
                            <CFormInput
                              size="sm"
                              id="stock-card-opening-qty"
                              type="number"
                              min="0"
                              step="0.0001"
                              placeholder="0"
                              value={draft.openingQuantity}
                              onChange={event => setDraft(current => ({ ...current, openingQuantity: event.target.value }))}
                            />
                          </CCol>
                        </CRow>
                        <div className="small text-body-secondary mt-1">
                          Miktar girilirse kart kaydedilirken seçilen depoya Devir Girişi fişi işlenir; birim maliyet alış fiyatıdır ({money(draft.purchasePrice)} TL).
                          Sonraki girişler mal kabul ve stok fişleriyle yapılır.
                        </div>
                      </div>
                    ) : (
                      <CAlert color="info" className="mb-0 py-2 small">
                        Set ürün stoğu kalemlerinden izlenir; açılış miktarı girilmez.
                      </CAlert>
                    )
                  ) : (
                    <>
                      <div>
                        <h4 className="h6 fw-semibold mb-2">Depo Bazlı Miktar Özeti</h4>
                        <CTable hover responsive className="tasko-cui-table border rounded mb-0" id="stock-card-balances">
                          <CTableHead>
                            <CTableRow>
                              <CTableHeaderCell>Depo</CTableHeaderCell>
                              <CTableHeaderCell>Miktar</CTableHeaderCell>
                              <CTableHeaderCell>Birim</CTableHeaderCell>
                              <CTableHeaderCell>Ortalama Maliyet</CTableHeaderCell>
                            </CTableRow>
                          </CTableHead>
                          <CTableBody>
                            {(detail?.balances ?? []).length === 0 && (
                              <CTableRow><CTableDataCell colSpan={4} className="text-center text-body-secondary">Bakiye yok.</CTableDataCell></CTableRow>
                            )}
                            {(detail?.balances ?? []).map(row => (
                              <CTableRow key={row.warehouseCode}>
                                <CTableDataCell>{row.warehouseCode} — {row.warehouseName}</CTableDataCell>
                                <CTableDataCell><strong>{qty(row.quantity)}</strong></CTableDataCell>
                                <CTableDataCell>{draft.unitCode}</CTableDataCell>
                                <CTableDataCell>{money(row.averageUnitCost)} TL</CTableDataCell>
                              </CTableRow>
                            ))}
                          </CTableBody>
                        </CTable>
                      </div>

                      <div>
                        <h4 className="h6 fw-semibold mb-2">Son Stok Hareketleri</h4>
                        <CTable hover responsive className="tasko-cui-table border rounded mb-0" id="stock-card-movements">
                          <CTableHead>
                            <CTableRow>
                              <CTableHeaderCell>Belge</CTableHeaderCell>
                              <CTableHeaderCell>Tarih</CTableHeaderCell>
                              <CTableHeaderCell>Tür</CTableHeaderCell>
                              <CTableHeaderCell>Depo</CTableHeaderCell>
                              <CTableHeaderCell>Miktar</CTableHeaderCell>
                              <CTableHeaderCell>Birim Maliyet</CTableHeaderCell>
                            </CTableRow>
                          </CTableHead>
                          <CTableBody>
                            {(detail?.movements ?? []).length === 0 && (
                              <CTableRow><CTableDataCell colSpan={6} className="text-center text-body-secondary">Hareket yok.</CTableDataCell></CTableRow>
                            )}
                            {(detail?.movements ?? []).map(row => (
                              <CTableRow key={`${row.documentNo}-${row.documentType}-${row.quantity}`}>
                                <CTableDataCell className="font-monospace">{row.documentNo}</CTableDataCell>
                                <CTableDataCell>{row.documentDate}</CTableDataCell>
                                <CTableDataCell>{documentLabels[row.documentType] ?? row.documentType}</CTableDataCell>
                                <CTableDataCell>{row.warehouseName}</CTableDataCell>
                                <CTableDataCell>{qty(row.quantity)}</CTableDataCell>
                                <CTableDataCell>{money(row.unitCost)} TL</CTableDataCell>
                              </CTableRow>
                            ))}
                          </CTableBody>
                        </CTable>
                      </div>
                    </>
                  )}
                </div>
              )}

              {tab === 'prices' && (
                <div className="d-flex flex-column gap-3">
                  <SectionHead
                    title="Fiyatlar"
                    mode={mode}
                    isNew={isNew}
                    onEdit={() => setMode('edit')}
                    onCancelEdit={cancelEdit}
                  />

                  {isReadOnly ? (
                    <CRow className="g-3">
                      <CCol md={3}><ReadField label="Alış Fiyatı" value={`${money(draft.purchasePrice)} TL`} /></CCol>
                      <CCol md={3}><ReadField label="Mağaza Satış Fiyatı" value={`${money(draft.storePrice)} TL`} /></CCol>
                      <CCol md={3}><ReadField label="Web Satış Fiyatı" value={`${money(draft.webPrice)} TL`} /></CCol>
                      <CCol md={3}><ReadField label="B2C Vitrin" value={draft.isPublishedOnB2C ? 'Yayında' : 'Kapalı'} /></CCol>
                      <CCol md={6}><ReadField label="Vitrin Adresi (Slug)" value={draft.slug} /></CCol>
                    </CRow>
                  ) : (
                    <div id="stock-card-prices">
                      <CRow className="g-2">
                        <CCol md={3}>
                          <CFormLabel htmlFor="stock-card-purchase-price">Alış Fiyatı (TL)</CFormLabel>
                          <CFormInput
                            size="sm"
                            id="stock-card-purchase-price"
                            type="number"
                            min="0"
                            step="0.01"
                            value={draft.purchasePrice}
                            onChange={event => setDraft(current => ({ ...current, purchasePrice: event.target.value }))}
                          />
                          <div className="form-text">Manuel girişte varsayılan birim maliyet</div>
                        </CCol>
                        <CCol md={3}>
                          <CFormLabel htmlFor="stock-card-store-price">Mağaza Satış Fiyatı (TL)</CFormLabel>
                          <CFormInput
                            size="sm"
                            id="stock-card-store-price"
                            type="number"
                            min="0"
                            step="0.01"
                            value={draft.storePrice}
                            onChange={event => setDraft(current => ({ ...current, storePrice: event.target.value }))}
                          />
                        </CCol>
                        <CCol md={3}>
                          <CFormLabel htmlFor="stock-card-web-price">Web Satış Fiyatı (TL)</CFormLabel>
                          <CFormInput
                            size="sm"
                            id="stock-card-web-price"
                            type="number"
                            min="0"
                            step="0.01"
                            value={draft.webPrice}
                            onChange={event => setDraft(current => ({ ...current, webPrice: event.target.value }))}
                          />
                          <div className="form-text">0 ise mağaza fiyatı kullanılır</div>
                        </CCol>
                        <CCol md={4}>
                          <CFormLabel htmlFor="stock-card-slug">Vitrin Adresi (Slug)</CFormLabel>
                          <CFormInput
                            size="sm"
                            id="stock-card-slug"
                            value={draft.slug}
                            maxLength={150}
                            placeholder="otomatik üretilir"
                            onChange={event => setDraft(current => ({ ...current, slug: slugify(event.target.value), slugTouched: true }))}
                          />
                        </CCol>
                        <CCol md={4} className="d-flex align-items-end gap-3 pb-1">
                          <CFormCheck id="stock-card-b2c" label="B2C Yayınla" checked={draft.isPublishedOnB2C} onChange={event => setDraft(current => ({ ...current, isPublishedOnB2C: event.target.checked }))} />
                        </CCol>
                        <CCol xs={12}>
                          <CFormLabel htmlFor="stock-card-web">Vitrin Açıklaması</CFormLabel>
                          <CFormTextarea id="stock-card-web" rows={2} value={draft.webDescription} onChange={event => setDraft(current => ({ ...current, webDescription: event.target.value }))} />
                        </CCol>
                      </CRow>
                    </div>
                  )}

                  {!isNew && (
                    <div>
                      <h4 className="h6 fw-semibold mb-2">Ürün Görselleri</h4>
                      {!isReadOnly && (
                        <div id="stock-card-images" className="mb-2">
                          <CRow className="g-2 align-items-end">
                            <CCol md={4}>
                              <CFormLabel htmlFor="stock-card-image-file">Dosya</CFormLabel>
                              <CFormInput size="sm" id="stock-card-image-file" name="file" type="file" accept="image/jpeg,image/png,image/webp,image/gif" />
                            </CCol>
                            <CCol md={4}>
                              <CFormLabel htmlFor="stock-card-image-url">veya URL</CFormLabel>
                              <CFormInput size="sm" id="stock-card-image-url" value={draft.imageUrl} placeholder="https://" onChange={event => setDraft(current => ({ ...current, imageUrl: event.target.value }))} />
                            </CCol>
                            <CCol md={2} className="pb-1">
                              <CFormCheck id="stock-card-image-cover" label="Kapak" checked={draft.imageCover} onChange={event => setDraft(current => ({ ...current, imageCover: event.target.checked }))} />
                            </CCol>
                            <CCol md={2}>
                              <CButton type="button" size="sm" color="primary" disabled={saving} onClick={uploadImage}>Ekle</CButton>
                            </CCol>
                          </CRow>
                        </div>
                      )}
                      <ul id="stock-card-image-list" className="d-flex flex-wrap gap-2 list-unstyled mb-0">
                        {(detail?.images ?? []).length === 0 && <li className="text-body-secondary small">Görsel yok.</li>}
                        {(detail?.images ?? []).map(image => (
                          <li key={image.id} className="border rounded p-2 d-flex align-items-center gap-2">
                            <img src={image.imageUrl} alt="" width="48" height="48" style={{ objectFit: 'cover', borderRadius: '0.35rem' }} />
                            <div className="d-flex flex-column gap-1">
                              <span className="small fw-semibold">{image.isCover ? 'Kapak' : `Sıra ${image.displayOrder}`}</span>
                              {!image.isCover && !isReadOnly && (
                                <CButton type="button" size="sm" color="light" className="tasko-btn-outline py-0 px-2" onClick={() => makeCover(image.id)}>
                                  Kapak yap
                                </CButton>
                              )}
                            </div>
                          </li>
                        ))}
                      </ul>
                    </div>
                  )}
                </div>
              )}

              {tab === 'variants' && (
                <>
                  <SectionHead
                    title="Varyant & Setler"
                    mode={mode}
                    isNew={isNew}
                    onEdit={() => setMode('edit')}
                    onCancelEdit={cancelEdit}
                  />
                  {isReadOnly ? (
                    <div className="d-flex flex-column gap-3">
                      <CRow className="g-3">
                        <CCol md={4}><ReadField label="Ana Ürün" value={parentObj ? `${parentObj.code} — ${parentObj.name}` : 'Bağımsız / Ana ürün'} /></CCol>
                        <CCol md={3}><ReadField label="Renk" value={draft.color} /></CCol>
                        <CCol md={3}><ReadField label="Boyut / Beden" value={draft.size} /></CCol>
                        <CCol md={2}><ReadField label="Set / Paket" value={draft.isBundle ? 'Evet' : 'Hayır'} /></CCol>
                      </CRow>
                      {draft.isBundle && (
                        <CTable hover responsive className="tasko-cui-table border rounded mb-0">
                          <CTableHead>
                            <CTableRow><CTableHeaderCell>Reçete Kalemi</CTableHeaderCell><CTableHeaderCell>Miktar</CTableHeaderCell></CTableRow>
                          </CTableHead>
                          <CTableBody>
                            {draft.components.length === 0 && (
                              <CTableRow><CTableDataCell colSpan={2} className="text-center text-body-secondary">Reçete boş.</CTableDataCell></CTableRow>
                            )}
                            {draft.components.map(item => {
                              const card = rows.find(row => row.id === item.stockCardId);
                              return (
                                <CTableRow key={item.stockCardId}>
                                  <CTableDataCell>{card ? `${card.code} — ${card.name}` : item.stockCardId}</CTableDataCell>
                                  <CTableDataCell>{item.quantity}</CTableDataCell>
                                </CTableRow>
                              );
                            })}
                          </CTableBody>
                        </CTable>
                      )}
                    </div>
                  ) : (
                    <div id="stock-card-variants">
                      <CRow className="g-2">
                        <CCol md={4}>
                          <CFormLabel htmlFor="stock-card-parent">Ana Ürün</CFormLabel>
                          <PickerField
                            id="stock-card-parent"
                            value={cardLabel(draft.parentProductId)}
                            placeholder="Yok (Bağımsız)"
                            browseLabel="Ana Ürün Seç"
                            onBrowse={() => setPicker('parent')}
                            onClear={draft.parentProductId ? () => setDraft(current => ({ ...current, parentProductId: '' })) : undefined}
                          />
                        </CCol>
                        <CCol md={3}>
                          <CFormLabel htmlFor="stock-card-color">Renk</CFormLabel>
                          <CFormInput size="sm" id="stock-card-color" value={draft.color} maxLength={32} onChange={event => setDraft(current => ({ ...current, color: event.target.value }))} />
                        </CCol>
                        <CCol md={3}>
                          <CFormLabel htmlFor="stock-card-size">Boyut / Beden</CFormLabel>
                          <CFormInput size="sm" id="stock-card-size" value={draft.size} maxLength={32} onChange={event => setDraft(current => ({ ...current, size: event.target.value }))} />
                        </CCol>
                        <CCol md={2} className="d-flex align-items-end pb-1">
                          <CFormCheck
                            id="stock-card-bundle"
                            label="Set / Paket"
                            checked={draft.isBundle}
                            onChange={event => setDraft(current => ({
                              ...current,
                              isBundle: event.target.checked,
                              parentProductId: event.target.checked ? '' : current.parentProductId,
                            }))}
                          />
                        </CCol>
                        {draft.isBundle && (
                          <CCol xs={12} className="mt-2">
                            <div id="stock-card-recipe" className="border rounded p-3">
                              <h4 className="h6 fw-semibold mb-2">Set Reçetesi</h4>
                              <CRow className="g-2 align-items-end mb-2">
                                <CCol md={6}>
                                  <CFormLabel htmlFor="stock-card-component">Kalem</CFormLabel>
                                  <PickerField
                                    id="stock-card-component"
                                    value={cardLabel(draft.componentId)}
                                    placeholder="Kalem seçin"
                                    browseLabel="Kalem Seç"
                                    onBrowse={() => setPicker('component')}
                                  />
                                </CCol>
                                <CCol md={3}>
                                  <CFormLabel htmlFor="stock-card-component-qty">Miktar</CFormLabel>
                                  <CFormInput size="sm" id="stock-card-component-qty" type="number" min="0.0001" step="0.0001" value={draft.componentQty} onChange={event => setDraft(current => ({ ...current, componentQty: event.target.value }))} />
                                </CCol>
                                <CCol md={3}>
                                  <CButton id="stock-card-component-add" type="button" size="sm" color="primary" onClick={addComponent}>
                                    Kalem Ekle
                                  </CButton>
                                </CCol>
                              </CRow>
                              <CTable hover responsive className="tasko-cui-table mb-0" id="stock-card-component-list">
                                <CTableHead>
                                  <CTableRow>
                                    <CTableHeaderCell>Kalem</CTableHeaderCell>
                                    <CTableHeaderCell>Miktar</CTableHeaderCell>
                                    <CTableHeaderCell className="text-end">İşlem</CTableHeaderCell>
                                  </CTableRow>
                                </CTableHead>
                                <CTableBody>
                                  {draft.components.length === 0 && (
                                    <CTableRow><CTableDataCell colSpan={3} className="text-center text-body-secondary">Reçete boş.</CTableDataCell></CTableRow>
                                  )}
                                  {draft.components.map(item => {
                                    const card = rows.find(row => row.id === item.stockCardId);
                                    return (
                                      <CTableRow key={item.stockCardId}>
                                        <CTableDataCell>{card ? `${card.code} — ${card.name}` : item.stockCardId}</CTableDataCell>
                                        <CTableDataCell>{item.quantity}</CTableDataCell>
                                        <CTableDataCell className="text-end">
                                          <CButton
                                            type="button"
                                            size="sm"
                                            color="danger"
                                            variant="ghost"
                                            onClick={() => setDraft(current => ({
                                              ...current,
                                              components: current.components.filter(line => line.stockCardId !== item.stockCardId),
                                            }))}
                                          >
                                            <Trash2 size={14} aria-hidden="true" />
                                          </CButton>
                                        </CTableDataCell>
                                      </CTableRow>
                                    );
                                  })}
                                </CTableBody>
                              </CTable>
                            </div>
                          </CCol>
                        )}
                      </CRow>
                    </div>
                  )}
                </>
              )}

              {tab === 'rates' && (
                <>
                  <SectionHead
                    title="Oranlar"
                    mode={mode}
                    isNew={isNew}
                    onEdit={() => setMode('edit')}
                    onCancelEdit={cancelEdit}
                  />
                  {isReadOnly ? (
                    <CRow className="g-3">
                      <CCol md={3}><ReadField label="Alış İskonto Oranı" value={`%${draft.purchaseDiscountRate}`} /></CCol>
                      <CCol md={3}><ReadField label="Satış İskonto Oranı" value={`%${draft.salesDiscountRate}`} /></CCol>
                      <CCol md={3}><ReadField label="Alış KDV" value={`%${draft.purchaseVatRate}`} /></CCol>
                      <CCol md={3}><ReadField label="Satış KDV" value={`%${draft.salesVatRate}`} /></CCol>
                      <CCol md={6}><ReadField label="Kategori Paketleme Varsayılanı" value={`${money(draft.packagingCost)} TL`} /></CCol>
                      <CCol md={6}><ReadField label="Kategori Komisyon Varsayılanı" value={`%${draft.commissionRate}`} /></CCol>
                    </CRow>
                  ) : (
                    <div id="stock-card-rates">
                      <CRow className="g-2">
                        <CCol md={3}>
                          <CFormLabel htmlFor="stock-card-purchase-discount">Alış İskonto (%)</CFormLabel>
                          <CFormInput
                            size="sm"
                            id="stock-card-purchase-discount"
                            type="number"
                            min="0"
                            max="100"
                            step="0.01"
                            value={draft.purchaseDiscountRate}
                            onChange={event => setDraft(current => ({ ...current, purchaseDiscountRate: event.target.value }))}
                          />
                        </CCol>
                        <CCol md={3}>
                          <CFormLabel htmlFor="stock-card-sales-discount">Satış İskonto (%)</CFormLabel>
                          <CFormInput
                            size="sm"
                            id="stock-card-sales-discount"
                            type="number"
                            min="0"
                            max="100"
                            step="0.01"
                            value={draft.salesDiscountRate}
                            onChange={event => setDraft(current => ({ ...current, salesDiscountRate: event.target.value }))}
                          />
                        </CCol>
                        <CCol md={3}>
                          <CFormLabel>Alış KDV (%)</CFormLabel>
                          <CFormSelect size="sm" value={draft.purchaseVatRate} onChange={event => setDraft(current => ({ ...current, purchaseVatRate: event.target.value }))}>
                            {vatRates.map(rate => <option key={rate} value={rate}>%{rate}</option>)}
                          </CFormSelect>
                        </CCol>
                        <CCol md={3}>
                          <CFormLabel>Satış KDV (%)</CFormLabel>
                          <CFormSelect size="sm" value={draft.salesVatRate} onChange={event => setDraft(current => ({ ...current, salesVatRate: event.target.value }))}>
                            {vatRates.map(rate => <option key={rate} value={rate}>%{rate}</option>)}
                          </CFormSelect>
                        </CCol>
                      </CRow>
                    </div>
                  )}
                </>
              )}
      </div>
    );

    const shellTabs: ErpFormTab[] = cardTabs.map(item => {
      const TabIcon = item.icon;
      return {
        key: item.id,
        label: item.label,
        icon: <TabIcon size={15} strokeWidth={1.9} aria-hidden="true" />,
        content: tabContent,
      };
    });

    editorView = (
      <ErpFormShell
        visible
        icon={<Package size={18} strokeWidth={2.1} aria-hidden="true" />}
        breadcrumb={['Stok Yönetimi', 'Stok Kartları']}
        title={isNew ? 'Yeni Stok Kartı' : (draft.name || detail?.name || 'Stok Kartı')}
        codeBadge={displayCode}
        statusBadge={{ tone: statusTone, label: statusLabel }}
        summaryStrip={summaryStrip}
        error={error}
        message={message}
        tabs={shellTabs}
        activeTab={tab}
        onTabChange={key => setTab(key as (typeof cardTabs)[number]['id'])}
        formId="stock-card-shell-form"
        saveButtonId="stock-card-save"
        saving={saving}
        readOnly={isReadOnly}
        extraActions={extraActions}
        onClose={() => { setEditor(null); setDetail(null); }}
        onSubmit={event => save(event, false)}
      />
    );

    if (formDisplayMode === 'page') {
      return editorView;
    }
  }

  const activeFilters: ErpActiveFilterChip[] = [];
  if (categoryFilter) {
    const cat = categories.find(item => item.code === categoryFilter);
    activeFilters.push({
      key: 'category',
      label: `Kategori: ${cat ? `${cat.code} — ${cat.name}` : categoryFilter}`,
      onRemove: () => setCategoryFilter(''),
    });
  }
  if (statusFilter !== 'all') {
    activeFilters.push({
      key: 'status',
      label: `Durum: ${statusFilter === 'active' ? 'Aktif' : 'Pasif'}`,
      onRemove: () => setStatusFilter('all'),
    });
  }

  const columns: ErpListColumn<StockCardListItem>[] = [
    {
      key: 'code',
      label: 'Kod',
      locked: true,
      render: row => <span className="tasko-code-link">{row.code}</span>,
      sortValue: row => row.code,
      filter: { type: 'text', value: row => row.code },
    },
    {
      key: 'barcode',
      label: 'Barkod',
      render: row => row.barcode || '—',
      sortValue: row => row.barcode ?? '',
      filter: { type: 'text', value: row => row.barcode ?? '' },
    },
    {
      key: 'name',
      label: 'Ad',
      locked: true,
      render: row => <strong>{row.name}</strong>,
      sortValue: row => row.name,
      filter: { type: 'text', value: row => row.name },
    },
    {
      key: 'category',
      label: 'Kategori',
      render: row => <ErpStatusBadge tone="info" label={row.categoryCode} />,
      sortValue: row => row.categoryCode,
      filter: {
        type: 'select',
        options: categories.map(item => ({ value: item.code, label: `${item.code} — ${item.name}` })),
        value: row => row.categoryCode,
      },
    },
    {
      key: 'onHand',
      label: 'Eldeki Stok',
      align: 'end',
      render: row => qty(row.onHand),
      sortValue: row => row.onHand,
    },
    {
      key: 'purchasePrice',
      label: 'Alış Fiyatı',
      align: 'end',
      render: row => `${money(row.purchasePrice)} TL`,
      sortValue: row => row.purchasePrice,
    },
    {
      key: 'storePrice',
      label: 'Mağaza Fiyatı',
      align: 'end',
      render: row => <strong>{money(row.storePrice)} TL</strong>,
      sortValue: row => row.storePrice,
    },
    {
      key: 'webPrice',
      label: 'Web Fiyatı',
      align: 'end',
      render: row => `${money(row.webPrice)} TL`,
      sortValue: row => row.webPrice,
    },
    {
      key: 'status',
      label: 'Durum',
      render: row => (
        <ErpStatusBadge
          tone={row.isActive ? 'success' : 'secondary'}
          label={row.isActive ? 'Aktif' : 'Pasif'}
        />
      ),
      sortValue: row => (row.isActive ? 'Aktif' : 'Pasif'),
      filter: {
        type: 'select',
        options: [
          { value: 'active', label: 'Aktif' },
          { value: 'passive', label: 'Pasif' },
        ],
        value: row => (row.isActive ? 'active' : 'passive'),
      },
    },
  ];

  return (
    <>
      <ErpListView
        storageKey="tasko.cols.stockCards"
      tableId="stock-card-list"
      searchId="stock-card-search"
      icon={<Package size={20} strokeWidth={2.1} />}
      title="Stok Kartları Listesi"
      subtitle="Stok kartları, kategori ön değerleri ve kanal fiyat yönetimi"
      error={error}
      message={message}
      searchValue={filter}
      searchPlaceholder="Kod, barkod veya ürün adı ara..."
      onSearchChange={setFilter}
      activeFilters={activeFilters}
      onResetFilters={() => { setCategoryFilter(''); setStatusFilter('all'); }}
      drawerFilters={(
        <>
          <div>
            <CFormLabel htmlFor="filter-stock-category">Kategori</CFormLabel>
            <CFormSelect
              id="filter-stock-category"
              size="sm"
              value={categoryFilter}
              onChange={event => setCategoryFilter(event.target.value)}
            >
              <option value="">Tüm Kategoriler</option>
              {categories.map(item => (
                <option key={item.id} value={item.code}>{item.code} — {item.name}</option>
              ))}
            </CFormSelect>
          </div>
          <div>
            <CFormLabel htmlFor="filter-stock-status">Durum</CFormLabel>
            <CFormSelect
              id="filter-stock-status"
              size="sm"
              value={statusFilter}
              onChange={event => setStatusFilter(event.target.value as 'all' | 'active' | 'passive')}
            >
              <option value="all">Tüm Durumlar</option>
              <option value="active">Aktif</option>
              <option value="passive">Pasif</option>
            </CFormSelect>
          </div>
        </>
      )}
      headerActions={(
        <CButton id="stock-card-new" type="button" size="sm" color="primary" onClick={openNew}>
          <Plus size={14} aria-hidden="true" />
          <span>Yeni Stok Kartı</span>
        </CButton>
      )}
      columns={columns}
      rows={visibleRows}
      rowKey={row => row.id}
      exportFileName="stok-kartlari"
      emptyText="Filtreye uygun ürün bulunamadı."
      rowActions={row => [
        {
          key: 'view',
          label: 'İncele',
          icon: <Eye size={14} aria-hidden="true" />,
          onClick: () => openCard(row, 'view'),
        },
        {
          key: 'edit',
          label: 'Değiştir',
          icon: <Pencil size={14} aria-hidden="true" />,
          onClick: () => openCard(row, 'edit'),
        },
        {
          key: 'delete',
          label: 'Sil (Pasife Al)',
          icon: <Trash2 size={14} aria-hidden="true" />,
          danger: true,
          disabled: !row.isActive,
          onClick: () => deactivateCard(row),
        },
        { type: 'divider', key: 'div-1' },
        {
          key: 'movements',
          label: 'Stok Hareket Listesi',
          icon: <ClipboardList size={14} aria-hidden="true" />,
          onClick: () => navigate(`${panelPath('/stok/defter')}?kart=${row.id}`),
        },
        {
          key: 'copy',
          label: 'Kopya Oluştur',
          icon: <Copy size={14} aria-hidden="true" />,
          onClick: () => copyCard(row),
        },
        {
          key: 'statement',
          label: 'Stok Ekstresi',
          icon: <FileSpreadsheet size={14} aria-hidden="true" />,
          onClick: () => navigate(`${panelPath('/raporlar/ekstre')}?kart=${row.id}`),
        },
      ]}
      />

      {editorView}
    </>
  );
}
