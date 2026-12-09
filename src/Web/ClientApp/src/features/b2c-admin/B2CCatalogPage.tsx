import { type FormEvent, useEffect, useState } from 'react';
import { CBadge, CButton, CFormCheck, CFormInput, CFormLabel, CFormSelect } from '@coreui/react';
import { CheckSquare, Download, Eye, EyeOff, Layers, Pencil, ShoppingBag, Square, Star, Upload } from 'lucide-react';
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
import { isString, oneOf, usePreference } from '../../shared/storage/preferences';
import { listStockCategories } from '../inventory/api/inventoryApi';
import {
  bulkUpdateB2CCatalog,
  exportB2CCatalogExcel,
  importB2CCatalogExcel,
  listB2CCatalog,
  saveB2CCatalogItem,
  type B2CBulkAction,
  type B2CCatalogItem,
  type B2CPriceMode,
} from './api/b2cAdminApi';

type CategoryOption = { id: number; code: string; name: string };
type StateFilter = 'all' | 'published' | 'unpublished' | 'warnings';
type StockFilter = 'all' | 'in' | 'out';
const isStateFilter = oneOf<StateFilter>('all', 'published', 'unpublished', 'warnings');
const isStockFilter = oneOf<StockFilter>('all', 'in', 'out');

const stateLabels: Record<StateFilter, string> = {
  all: 'Tümü',
  published: 'Vitrinde',
  unpublished: 'Yayında değil',
  warnings: 'Sorunlu / uyarılı',
};

function money(value: number) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

export function B2CCatalogPage() {
  const { formDisplayMode } = useUiPreferences();
  const [state, setState, resetState] = usePreference<StateFilter>('filters.b2cCatalog.state', 'all', isStateFilter);
  const [categoryFilter, setCategoryFilter, resetCategoryFilter] = usePreference('filters.b2cCatalog.category', '', isString);
  const [stockFilter, setStockFilter, resetStockFilter] = usePreference<StockFilter>('filters.b2cCatalog.stock', 'all', isStockFilter);
  const [rows, setRows] = useState<B2CCatalogItem[]>([]);
  const [categories, setCategories] = useState<CategoryOption[]>([]);
  const [search, setSearch] = useState('');
  const [selected, setSelected] = useState<number[]>([]);
  const [editor, setEditor] = useState<B2CCatalogItem | null>(null);
  const [bulkOpen, setBulkOpen] = useState(false);
  const [importOpen, setImportOpen] = useState(false);
  const [importFile, setImportFile] = useState<File | null>(null);
  const [bulkCategoryId, setBulkCategoryId] = useState('');
  const [priceMode, setPriceMode] = useState<B2CPriceMode>('PercentageAdjust');
  const [percentage, setPercentage] = useState('-15');
  const [fixedPrice, setFixedPrice] = useState('');
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [modalError, setModalError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const load = async () => {
    const [catalog, categoryRows] = await Promise.all([listB2CCatalog(), listStockCategories()]);
    setRows(catalog);
    setCategories(categoryRows.map(item => ({ id: item.id, code: item.code, name: item.name })));
  };

  useEffect(() => {
    load().catch(reason => setError(errorText(reason)));
  }, []);

  const persist = async (row: B2CCatalogItem) => {
    await saveB2CCatalogItem(row.stockCardId, {
      categoryId: Number(row.categoryId),
      isPublished: Boolean(row.isPublished),
      salePrice: Number(row.salePrice || 0),
      isFeatured: Boolean(row.isFeatured),
      displayOrder: Number(row.displayOrder ?? 100),
    });
    await load();
  };

  const quickUpdate = async (row: B2CCatalogItem, next: Partial<B2CCatalogItem>, text: string) => {
    setError('');
    setMessage('');
    try {
      await persist({ ...row, ...next });
      setMessage(text);
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const save = async (event: FormEvent) => {
    event.preventDefault();
    if (!editor) return;
    setSaving(true);
    setFormError('');
    setMessage('');
    try {
      await persist(editor);
      setMessage(`${editor.name} kaydedildi.`);
      setEditor(null);
    } catch (reason) {
      setFormError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const runBulk = async (action: B2CBulkAction, extra: Record<string, unknown> = {}) => {
    if (selected.length === 0) return;
    setSaving(true);
    setModalError('');
    setMessage('');
    try {
      const result = await bulkUpdateB2CCatalog({ action, stockCardIds: selected, ...extra });
      setMessage(`${result.updatedCount} ürün güncellendi.`);
      setSelected([]);
      setBulkOpen(false);
      await load();
    } catch (reason) {
      setModalError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const runImport = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!importFile) return;
    setSaving(true);
    setModalError('');
    setMessage('');
    try {
      const result = await importB2CCatalogExcel(importFile);
      setMessage(`${result.updatedCount} ürün Excel ile güncellendi.${result.errors?.length ? ` Uyarı: ${result.errors.join(' ')}` : ''}`);
      setImportOpen(false);
      setImportFile(null);
      await load();
    } catch (reason) {
      setModalError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const toggle = (id: number) => {
    setSelected(current => current.includes(id) ? current.filter(item => item !== id) : [...current, id]);
  };

  const needle = search.trim().toLocaleLowerCase('tr-TR');
  const visibleRows = rows.filter(row => {
    if (state === 'published' && !row.isPublished) return false;
    if (state === 'unpublished' && row.isPublished) return false;
    if (state === 'warnings' && !(row.visibilityWarnings?.length > 0)) return false;
    if (categoryFilter && String(row.categoryId) !== categoryFilter) return false;
    if (stockFilter === 'in' && row.storefrontQuantity <= 0) return false;
    if (stockFilter === 'out' && row.storefrontQuantity > 0) return false;
    return !needle || `${row.code} ${row.name}`.toLocaleLowerCase('tr-TR').includes(needle);
  });
  const allSelected = visibleRows.length > 0 && visibleRows.every(row => selected.includes(row.stockCardId));

  const counts: Record<StateFilter, number> = {
    all: rows.length,
    published: rows.filter(row => row.isPublished).length,
    unpublished: rows.filter(row => !row.isPublished).length,
    warnings: rows.filter(row => (row.visibilityWarnings?.length ?? 0) > 0).length,
  };

  const categoryName = (id: string) => categories.find(item => String(item.id) === id)?.name ?? id;

  const resetAll = () => {
    resetState();
    resetCategoryFilter();
    resetStockFilter();
  };

  const activeFilters: ErpActiveFilterChip[] = [
    ...(state !== 'all' ? [{ key: 'state', label: `Durum: ${stateLabels[state]}`, onRemove: resetState }] : []),
    ...(categoryFilter ? [{ key: 'category', label: `Kategori: ${categoryName(categoryFilter)}`, onRemove: resetCategoryFilter }] : []),
    ...(stockFilter !== 'all' ? [{ key: 'stock', label: stockFilter === 'in' ? 'Vitrin stoğu var' : 'Vitrin stoğu yok', onRemove: resetStockFilter }] : []),
  ];

  const columns: ErpListColumn<B2CCatalogItem>[] = [
    {
      key: 'select',
      label: 'Seç',
      locked: true,
      render: row => (
        <span onClick={event => event.stopPropagation()}>
          <CFormCheck aria-label={`${row.name} seç`} checked={selected.includes(row.stockCardId)} onChange={() => toggle(row.stockCardId)} />
        </span>
      ),
    },
    { key: 'code', label: 'Kod', locked: true, render: row => <span className="tasko-code-link">{row.code}</span> },
    { key: 'name', label: 'Ürün', locked: true, render: row => <strong>{row.name}</strong> },
    { key: 'category', label: 'Kategori', render: row => row.categoryName },
    { key: 'onHand', label: 'Stok', align: 'end', render: row => row.onHand },
    { key: 'storefront', label: 'Vitrin Stoğu', align: 'end', render: row => row.storefrontQuantity },
    {
      key: 'warnings',
      label: 'Uyarı',
      render: row => ((row.visibilityWarnings ?? []).length === 0
        ? '—'
        : (
          <span className="d-inline-flex flex-wrap gap-1">
            {row.visibilityWarnings.map(warning => <CBadge key={warning} color="warning" className="fw-normal">{warning}</CBadge>)}
          </span>
        )),
    },
    {
      key: 'published',
      label: 'Yayında',
      render: row => (row.isPublished ? <ErpStatusBadge tone="success" label="Vitrinde" /> : <ErpStatusBadge tone="secondary" label="Yayında değil" />),
    },
    { key: 'price', label: 'B2C Fiyat', align: 'end', render: row => `${money(row.salePrice)} TL` },
    {
      key: 'featured',
      label: 'Öne Çıkan',
      render: row => (row.isFeatured ? <Star size={15} fill="currentColor" className="text-warning" aria-label="Öne çıkan" /> : '—'),
    },
    { key: 'order', label: 'Sıra', align: 'end', defaultHidden: true, render: row => row.displayOrder ?? 100 },
  ];

  const showList = editor === null || formDisplayMode === 'drawer';

  return (
    <>
      {showList && (
        <ErpListView
          storageKey="b2cCatalog"
          tableId="b2c-catalog"
          searchId="b2c-catalog-search"
          icon={<ShoppingBag size={20} strokeWidth={2.1} />}
          title="Vitrin Ürün Kataloğu"
          subtitle={`${counts.published} vitrinde · ${counts.unpublished} yayında değil · ${counts.warnings} uyarılı`}
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Kod veya ürün adı ara..."
          onSearchChange={setSearch}
          drawerFilters={(
            <>
              <div>
                <CFormLabel htmlFor="b2c-catalog-state">Durum</CFormLabel>
                <CFormSelect id="b2c-catalog-state" size="sm" value={state} onChange={event => setState(event.target.value as StateFilter)}>
                  {(Object.keys(stateLabels) as StateFilter[]).map(key => (
                    <option key={key} value={key}>{stateLabels[key]} ({counts[key]})</option>
                  ))}
                </CFormSelect>
              </div>
              <div>
                <CFormLabel htmlFor="b2c-catalog-category">Kategori</CFormLabel>
                <CFormSelect id="b2c-catalog-category" size="sm" value={categoryFilter} onChange={event => setCategoryFilter(event.target.value)}>
                  <option value="">Tüm kategoriler</option>
                  {categories.map(category => <option key={category.id} value={String(category.id)}>{category.code} — {category.name}</option>)}
                </CFormSelect>
              </div>
              <div>
                <CFormLabel htmlFor="b2c-catalog-stock">Vitrin stoğu</CFormLabel>
                <CFormSelect id="b2c-catalog-stock" size="sm" value={stockFilter} onChange={event => setStockFilter(event.target.value as StockFilter)}>
                  <option value="all">Tüm stok</option>
                  <option value="in">Vitrin stoğu var</option>
                  <option value="out">Vitrin stoğu yok</option>
                </CFormSelect>
              </div>
            </>
          )}
          activeFilters={activeFilters}
          onResetFilters={resetAll}
          headerActions={(
            <>
              <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => exportB2CCatalogExcel().catch(reason => setError(errorText(reason)))}>
                <Download size={14} aria-hidden="true" />
                <span>Dışa Aktar</span>
              </CButton>
              <CButton id="b2c-catalog-import" type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => { setModalError(''); setImportOpen(true); }}>
                <Upload size={14} aria-hidden="true" />
                <span>Excel ile Güncelle</span>
              </CButton>
            </>
          )}
          toolbar={(
            <>
              <CButton type="button" size="sm" color="light" className="tasko-btn-outline" disabled={visibleRows.length === 0}
                onClick={() => setSelected(allSelected ? [] : visibleRows.map(row => row.stockCardId))}>
                {allSelected ? <Square size={14} aria-hidden="true" /> : <CheckSquare size={14} aria-hidden="true" />}
                <span>{allSelected ? 'Seçimi Kaldır' : 'Tümünü Seç'}</span>
              </CButton>
              <CButton id="b2c-bulk-open" type="button" size="sm" color="primary" disabled={selected.length === 0} onClick={() => { setModalError(''); setBulkOpen(true); }}>
                <Layers size={14} aria-hidden="true" />
                <span>Toplu İşlem ({selected.length})</span>
              </CButton>
            </>
          )}
          columns={columns}
          rows={visibleRows}
          rowKey={row => row.stockCardId}
          onRowClick={row => { setFormError(''); setEditor(row); }}
          emptyText="Kayıt yok."
          rowActions={row => [
            { key: 'edit', label: 'Değiştir', icon: <Pencil size={14} aria-hidden="true" />, onClick: () => { setFormError(''); setEditor(row); } },
            {
              key: 'publish',
              label: row.isPublished ? 'Yayından Kaldır' : 'Vitrinde Yayınla',
              icon: row.isPublished ? <EyeOff size={14} aria-hidden="true" /> : <Eye size={14} aria-hidden="true" />,
              onClick: () => quickUpdate(
                row,
                { isPublished: !row.isPublished, isFeatured: row.isPublished ? false : row.isFeatured },
                `${row.name} ${row.isPublished ? 'yayından kaldırıldı' : 'vitrinde yayınlandı'}.`,
              ),
            },
            {
              key: 'feature',
              label: row.isFeatured ? 'Öne Çıkarmayı Kaldır' : 'Öne Çıkar',
              icon: <Star size={14} aria-hidden="true" />,
              onClick: () => quickUpdate(
                row,
                { isFeatured: !row.isFeatured, isPublished: row.isFeatured ? row.isPublished : true },
                `${row.name} ${row.isFeatured ? 'öne çıkanlardan çıkarıldı' : 'öne çıkarıldı'}.`,
              ),
            },
          ]}
        />
      )}

      <ErpFormShell
        visible={editor !== null}
        icon={<ShoppingBag size={18} aria-hidden="true" />}
        breadcrumb={['B2C Vitrin', 'Vitrin Ürün Kataloğu']}
        title={editor?.name ?? 'Ürün'}
        subtitle={editor ? `Stok ${editor.onHand} · Vitrin stoğu ${editor.storefrontQuantity}` : undefined}
        codeBadge={editor?.code}
        statusBadge={editor ? (editor.isPublished ? { tone: 'success', label: 'Vitrinde' } : { tone: 'secondary', label: 'Yayında değil' }) : undefined}
        formId="b2c-catalog-form"
        saveButtonId="b2c-catalog-save"
        onClose={() => setEditor(null)}
        onSubmit={save}
        error={formError}
        saving={saving}
        generalTab={editor && (
          <div className="d-flex flex-column gap-3">
            <div>
              <CFormLabel htmlFor="b2c-item-category">Kategori</CFormLabel>
              <CFormSelect id="b2c-item-category" size="sm" value={editor.categoryId} onChange={event => setEditor({ ...editor, categoryId: Number(event.target.value) })}>
                {categories.map(category => <option key={category.id} value={category.id}>{category.code} — {category.name}</option>)}
              </CFormSelect>
            </div>
            <div>
              <CFormLabel htmlFor="b2c-item-price">B2C fiyat (TL)</CFormLabel>
              <CFormInput id="b2c-item-price" size="sm" type="number" min="0" step="0.01" value={editor.salePrice} onChange={event => setEditor({ ...editor, salePrice: Number(event.target.value || 0) })} />
            </div>
            <CFormCheck
              id="b2c-item-published"
              label="Vitrinde yayınla"
              checked={editor.isPublished}
              onChange={event => setEditor({ ...editor, isPublished: event.target.checked, isFeatured: event.target.checked ? editor.isFeatured : false })}
            />
          </div>
        )}
        detailTab={editor && (
          <div className="d-flex flex-column gap-3">
            <CFormCheck
              id="b2c-item-featured"
              label="Öne çıkan ürün"
              checked={editor.isFeatured}
              onChange={event => setEditor({ ...editor, isFeatured: event.target.checked, isPublished: event.target.checked ? true : editor.isPublished })}
            />
            <div>
              <CFormLabel htmlFor="b2c-item-order">Sıra no</CFormLabel>
              <CFormInput id="b2c-item-order" size="sm" type="number" min="0" step="1" value={editor.displayOrder ?? 100} onChange={event => setEditor({ ...editor, displayOrder: Number(event.target.value || 0) })} />
            </div>
            {(editor.visibilityWarnings ?? []).length > 0 && (
              <div className="d-flex flex-wrap gap-1">
                {editor.visibilityWarnings.map(warning => <CBadge key={warning} color="warning" className="fw-normal">{warning}</CBadge>)}
              </div>
            )}
          </div>
        )}
      />

      <ErpQuickModal
        visible={bulkOpen}
        title="Toplu İşlem"
        subtitle={`${selected.length} ürün seçili`}
        onClose={() => setBulkOpen(false)}
      >
        <div className="d-flex flex-column gap-3 tasko-calm-form">
          {modalError && <div className="alert alert-danger mb-0 py-2 small" role="alert">{modalError}</div>}
          <div className="d-flex flex-wrap gap-2">
            <CButton type="button" size="sm" color="primary" disabled={saving} onClick={() => runBulk('Publish')}>Yayınla</CButton>
            <CButton type="button" size="sm" color="light" className="tasko-btn-outline" disabled={saving} onClick={() => runBulk('Unpublish')}>Yayından Kaldır</CButton>
            <CButton type="button" size="sm" color="light" className="tasko-btn-outline" disabled={saving} onClick={() => runBulk('SetFeatured')}>Öne Çıkar</CButton>
            <CButton type="button" size="sm" color="light" className="tasko-btn-outline" disabled={saving} onClick={() => runBulk('AutoOrder', { autoOrderStart: 10, autoOrderStep: 10 })}>Sıra 10, 20, 30…</CButton>
          </div>
          <div className="d-flex align-items-end gap-2 border-top pt-3">
            <div className="flex-grow-1">
              <CFormLabel htmlFor="b2c-bulk-category">Kategori ata</CFormLabel>
              <CFormSelect id="b2c-bulk-category" size="sm" value={bulkCategoryId} onChange={event => setBulkCategoryId(event.target.value)}>
                <option value="">Seçiniz</option>
                {categories.map(category => <option key={category.id} value={category.id}>{category.name}</option>)}
              </CFormSelect>
            </div>
            <CButton type="button" size="sm" color="light" className="tasko-btn-outline" disabled={!bulkCategoryId || saving}
              onClick={() => runBulk('SetCategory', { categoryId: Number(bulkCategoryId) })}>
              Ata
            </CButton>
          </div>
          <div className="d-flex align-items-end gap-2 border-top pt-3">
            <div className="flex-grow-1">
              <CFormLabel htmlFor="b2c-bulk-price-mode">Fiyat sihirbazı</CFormLabel>
              <CFormSelect id="b2c-bulk-price-mode" size="sm" value={priceMode} onChange={event => setPriceMode(event.target.value as B2CPriceMode)}>
                <option value="CopyStorePrice">Mağaza fiyatını kopyala</option>
                <option value="PercentageAdjust">% indirim / zam</option>
                <option value="FixedPrice">Sabit fiyat</option>
              </CFormSelect>
            </div>
            {priceMode === 'PercentageAdjust' && (
              <CFormInput size="sm" aria-label="Yüzde" type="number" style={{ maxWidth: 110 }} value={percentage} onChange={event => setPercentage(event.target.value)} />
            )}
            {priceMode === 'FixedPrice' && (
              <CFormInput size="sm" aria-label="Sabit fiyat" type="number" min="0" step="0.01" style={{ maxWidth: 130 }} value={fixedPrice} onChange={event => setFixedPrice(event.target.value)} />
            )}
            <CButton type="button" size="sm" color="light" className="tasko-btn-outline" disabled={saving}
              onClick={() => runBulk('UpdatePrice', {
                priceMode,
                percentage: priceMode === 'PercentageAdjust' ? Number(percentage || 0) : undefined,
                fixedPrice: priceMode === 'FixedPrice' ? Number(fixedPrice || 0) : undefined,
              })}>
              Uygula
            </CButton>
          </div>
        </div>
      </ErpQuickModal>

      <ErpQuickModal
        visible={importOpen}
        title="Excel ile Toplu Güncelle"
        subtitle="Dışa aktarılan katalog dosyasını düzenleyip yükleyin"
        onClose={() => setImportOpen(false)}
        footer={(
          <>
            <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setImportOpen(false)}>Vazgeç</CButton>
            <CButton type="submit" form="b2c-import-form" size="sm" color="primary" disabled={!importFile || saving}>Yükle</CButton>
          </>
        )}
      >
        <form id="b2c-import-form" className="d-flex flex-column gap-3" onSubmit={runImport}>
          {modalError && <div className="alert alert-danger mb-0 py-2 small" role="alert">{modalError}</div>}
          <div>
            <CFormLabel htmlFor="b2c-import-file">Excel dosyası (.xlsx)</CFormLabel>
            <CFormInput id="b2c-import-file" size="sm" type="file" accept=".xlsx" onChange={event => setImportFile(event.target.files?.[0] ?? null)} />
          </div>
        </form>
      </ErpQuickModal>
    </>
  );
}
