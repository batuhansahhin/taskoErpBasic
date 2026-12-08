import { Check, Star } from 'lucide-react';
import { useEffect, useMemo, useRef, useState } from 'react';
import { errorText } from '../../shared/api/httpClient';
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
type TabKey = 'all' | 'published' | 'unpublished' | 'warnings';

export function B2CCatalogPage() {
  const [rows, setRows] = useState<B2CCatalogItem[]>([]);
  const [categories, setCategories] = useState<CategoryOption[]>([]);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');
  const [tab, setTab] = useState<TabKey>('all');
  const [search, setSearch] = useState('');
  const [categoryFilter, setCategoryFilter] = useState('');
  const [stockFilter, setStockFilter] = useState<'all' | 'in' | 'out'>('all');
  const [pageSize, setPageSize] = useState(50);
  const [page, setPage] = useState(1);
  const [selected, setSelected] = useState<number[]>([]);
  const [savedIds, setSavedIds] = useState<Record<number, number>>({});
  const [bulkCategoryId, setBulkCategoryId] = useState('');
  const [priceMode, setPriceMode] = useState<B2CPriceMode>('PercentageAdjust');
  const [percentage, setPercentage] = useState('-15');
  const [fixedPrice, setFixedPrice] = useState('');
  const fileRef = useRef<HTMLInputElement>(null);

  const load = async () => {
    const [catalog, categoryRows] = await Promise.all([listB2CCatalog(), listStockCategories()]);
    setRows(catalog);
    setCategories(categoryRows.map((item: CategoryOption) => ({ id: item.id, code: item.code, name: item.name })));
  };

  useEffect(() => {
    load().catch(reason => setError(errorText(reason)));
  }, []);

  const filtered = useMemo(() => {
    const needle = search.trim().toLocaleLowerCase('tr-TR');
    return rows.filter(row => {
      if (tab === 'published' && !row.isPublished) return false;
      if (tab === 'unpublished' && row.isPublished) return false;
      if (tab === 'warnings' && !(row.visibilityWarnings?.length > 0)) return false;
      if (categoryFilter && String(row.categoryId) !== categoryFilter) return false;
      if (stockFilter === 'in' && row.storefrontQuantity <= 0) return false;
      if (stockFilter === 'out' && row.storefrontQuantity > 0) return false;
      if (!needle) return true;
      return `${row.code} ${row.name}`.toLocaleLowerCase('tr-TR').includes(needle);
    });
  }, [rows, tab, search, categoryFilter, stockFilter]);

  const pageCount = Math.max(1, Math.ceil(filtered.length / pageSize));
  const currentPage = Math.min(page, pageCount);
  const pageRows = filtered.slice((currentPage - 1) * pageSize, currentPage * pageSize);

  useEffect(() => {
    setPage(1);
  }, [tab, search, categoryFilter, stockFilter, pageSize]);

  const markSaved = (id: number) => {
    setSavedIds(current => ({ ...current, [id]: Date.now() }));
  };

  const patch = (id: number, next: Partial<B2CCatalogItem>) => {
    setRows(current => current.map(row => row.stockCardId === id ? { ...row, ...next } : row));
  };

  const autosave = async (row: B2CCatalogItem, next: Partial<B2CCatalogItem>) => {
    const merged = { ...row, ...next };
    patch(row.stockCardId, next);
    setError('');
    try {
      await saveB2CCatalogItem(row.stockCardId, {
        categoryId: Number(merged.categoryId),
        isPublished: Boolean(merged.isPublished),
        salePrice: Number(merged.salePrice || 0),
        isFeatured: Boolean(merged.isFeatured),
        displayOrder: Number(merged.displayOrder ?? 100),
      });
      markSaved(row.stockCardId);
    } catch (reason) {
      setError(errorText(reason));
      await load().catch(() => undefined);
    }
  };

  const toggleSelect = (id: number) => {
    setSelected(current => current.includes(id) ? current.filter(item => item !== id) : [...current, id]);
  };

  const toggleSelectPage = () => {
    const ids = pageRows.map(row => row.stockCardId);
    const allSelected = ids.every(id => selected.includes(id));
    setSelected(current => allSelected
      ? current.filter(id => !ids.includes(id))
      : Array.from(new Set([...current, ...ids])));
  };

  const runBulk = async (action: B2CBulkAction, extra: Record<string, unknown> = {}) => {
    if (selected.length === 0) return;
    setError('');
    setMessage('');
    try {
      const result = await bulkUpdateB2CCatalog({
        action,
        stockCardIds: selected,
        ...extra,
      });
      setMessage(`${result.updatedCount} ürün güncellendi.`);
      setSelected([]);
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const counts = {
    all: rows.length,
    published: rows.filter(row => row.isPublished).length,
    unpublished: rows.filter(row => !row.isPublished).length,
    warnings: rows.filter(row => (row.visibilityWarnings?.length ?? 0) > 0).length,
  };

  return (
    <div className="b2c-catalog-page">
      <div className="b2c-catalog-header">
        <h2>Vitrin Ürün Kataloğu</h2>
        <div className="b2c-catalog-actions">
          <button type="button" className="outline" onClick={() => exportB2CCatalogExcel().catch(reason => setError(errorText(reason)))}>
            Excel İndir
          </button>
          <button type="button" onClick={() => fileRef.current?.click()}>Excel İle Toplu Güncelle</button>
          <input
            ref={fileRef}
            type="file"
            accept=".xlsx"
            hidden
            onChange={async event => {
              const file = event.target.files?.[0];
              event.target.value = '';
              if (!file) return;
              setError('');
              setMessage('');
              try {
                const result = await importB2CCatalogExcel(file);
                setMessage(`${result.updatedCount} ürün Excel ile güncellendi.${result.errors?.length ? ` Uyarı: ${result.errors.join(' ')}` : ''}`);
                await load();
              } catch (reason) {
                setError(errorText(reason));
              }
            }}
          />
        </div>
      </div>
      {error && <p role="alert">{error}</p>}
      {message && <p>{message}</p>}

      <div className="b2c-catalog-tabs" role="tablist">
        {([
          ['all', `Tümü (${counts.all})`],
          ['published', `Vitrinde (${counts.published})`],
          ['unpublished', `Yayında Değil (${counts.unpublished})`],
          ['warnings', `Sorunlu / Uyarılı (${counts.warnings})`],
        ] as const).map(([key, label]) => (
          <button key={key} type="button" role="tab" aria-selected={tab === key} className={tab === key ? '' : 'outline'} onClick={() => setTab(key)}>
            {label}
          </button>
        ))}
      </div>

      <div className="b2c-catalog-filters">
        <input aria-label="Ara" placeholder="Kod veya ürün adı" value={search} onChange={event => setSearch(event.target.value)} />
        <select aria-label="Kategori filtresi" value={categoryFilter} onChange={event => setCategoryFilter(event.target.value)}>
          <option value="">Tüm kategoriler</option>
          {categories.map(category => <option key={category.id} value={category.id}>{category.code} — {category.name}</option>)}
        </select>
        <select aria-label="Stok filtresi" value={stockFilter} onChange={event => setStockFilter(event.target.value as 'all' | 'in' | 'out')}>
          <option value="all">Tüm stok</option>
          <option value="in">Vitrin stoğu var</option>
          <option value="out">Vitrin stoğu yok</option>
        </select>
        <select aria-label="Sayfa boyutu" value={pageSize} onChange={event => setPageSize(Number(event.target.value))}>
          <option value={25}>25</option>
          <option value={50}>50</option>
          <option value={100}>100</option>
        </select>
      </div>

      <div className="table-scroll">
        <table id="b2c-catalog">
          <thead>
            <tr>
              <th>
                <input
                  type="checkbox"
                  aria-label="Sayfadaki ürünleri seç"
                  checked={pageRows.length > 0 && pageRows.every(row => selected.includes(row.stockCardId))}
                  onChange={toggleSelectPage}
                />
              </th>
              <th>Ürün</th>
              <th>Kategori</th>
              <th>Stok</th>
              <th>Vitrin stoğu</th>
              <th>Uyarı</th>
              <th>Yayında</th>
              <th>B2C fiyat</th>
              <th>Öne çıkar</th>
              <th>Sıra no</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            {pageRows.length === 0 && <tr><td colSpan={11}>Kayıt yok.</td></tr>}
            {pageRows.map(row => (
              <tr key={row.stockCardId}>
                <td>
                  <input
                    type="checkbox"
                    aria-label={`${row.name} seç`}
                    checked={selected.includes(row.stockCardId)}
                    onChange={() => toggleSelect(row.stockCardId)}
                  />
                </td>
                <td>{row.code} {row.name}</td>
                <td>
                  <select
                    aria-label={`${row.name} kategori`}
                    value={row.categoryId}
                    onChange={event => autosave(row, { categoryId: Number(event.target.value) })}
                  >
                    {categories.map(category => (
                      <option key={category.id} value={category.id}>{category.code} — {category.name}</option>
                    ))}
                  </select>
                </td>
                <td>{row.onHand}</td>
                <td>{row.storefrontQuantity}</td>
                <td>
                  {(row.visibilityWarnings ?? []).map(warning => (
                    <span key={warning} className="badge warning" style={{ marginRight: '0.35rem' }}>{warning}</span>
                  ))}
                </td>
                <td>
                  <label>
                    <input
                      aria-label={`${row.name} yayında`}
                      type="checkbox"
                      role="switch"
                      checked={row.isPublished}
                      onChange={event => autosave(row, { isPublished: event.target.checked, isFeatured: event.target.checked ? row.isFeatured : false })}
                    />
                    Vitrinde
                  </label>
                </td>
                <td>
                  <input
                    aria-label={`${row.name} fiyat`}
                    type="number"
                    min="0"
                    step="0.01"
                    value={row.salePrice}
                    onChange={event => patch(row.stockCardId, { salePrice: Number(event.target.value || 0) })}
                    onBlur={event => autosave(row, { salePrice: Number(event.target.value || 0) })}
                  />
                </td>
                <td>
                  <button
                    type="button"
                    aria-label={`${row.name} öne çıkar`}
                    aria-pressed={row.isFeatured}
                    className={row.isFeatured ? 'contrast' : 'outline'}
                    onClick={() => autosave(row, { isFeatured: !row.isFeatured, isPublished: !row.isFeatured ? true : row.isPublished })}
                  >
                    <Star size={16} fill={row.isFeatured ? 'currentColor' : 'none'} />
                  </button>
                </td>
                <td>
                  <input
                    aria-label={`${row.name} sıra`}
                    type="number"
                    min="0"
                    step="1"
                    value={row.displayOrder ?? 100}
                    onChange={event => patch(row.stockCardId, { displayOrder: Number(event.target.value || 0) })}
                    onBlur={event => autosave(row, { displayOrder: Number(event.target.value || 0) })}
                  />
                </td>
                <td aria-live="polite">
                  {savedIds[row.stockCardId] ? <Check size={16} color="#1a7f37" aria-label="Kaydedildi" /> : null}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <div className="b2c-catalog-pager">
        <button type="button" className="outline" disabled={currentPage <= 1} onClick={() => setPage(value => value - 1)}>Önceki</button>
        <span>Sayfa {currentPage} / {pageCount} · {filtered.length} ürün</span>
        <button type="button" className="outline" disabled={currentPage >= pageCount} onClick={() => setPage(value => value + 1)}>Sonraki</button>
      </div>

      {selected.length > 0 && (
        <div className="b2c-bulk-bar" role="region" aria-label="Toplu işlemler">
          <strong>{selected.length} seçili</strong>
          <button type="button" onClick={() => runBulk('Publish')}>Toplu Yayınla</button>
          <button type="button" className="outline" onClick={() => runBulk('Unpublish')}>Yayından Kaldır</button>
          <button type="button" className="outline" onClick={() => runBulk('SetFeatured')}>Öne Çıkar</button>
          <label>
            Kategori
            <select value={bulkCategoryId} onChange={event => setBulkCategoryId(event.target.value)}>
              <option value="">Seç</option>
              {categories.map(category => <option key={category.id} value={category.id}>{category.name}</option>)}
            </select>
          </label>
          <button
            type="button"
            disabled={!bulkCategoryId}
            onClick={() => runBulk('SetCategory', { categoryId: Number(bulkCategoryId) })}
          >
            Kategori Ata
          </button>
          <label>
            Fiyat
            <select value={priceMode} onChange={event => setPriceMode(event.target.value as B2CPriceMode)}>
              <option value="CopyStorePrice">Mağaza fiyatını kopyala</option>
              <option value="PercentageAdjust">% indirim/zam</option>
              <option value="FixedPrice">Sabit fiyat</option>
            </select>
          </label>
          {priceMode === 'PercentageAdjust' && (
            <input aria-label="Yüzde" type="number" value={percentage} onChange={event => setPercentage(event.target.value)} />
          )}
          {priceMode === 'FixedPrice' && (
            <input aria-label="Sabit fiyat" type="number" min="0" step="0.01" value={fixedPrice} onChange={event => setFixedPrice(event.target.value)} />
          )}
          <button
            type="button"
            onClick={() => runBulk('UpdatePrice', {
              priceMode,
              percentage: priceMode === 'PercentageAdjust' ? Number(percentage || 0) : undefined,
              fixedPrice: priceMode === 'FixedPrice' ? Number(fixedPrice || 0) : undefined,
            })}
          >
            Toplu Fiyat Sihirbazı
          </button>
          <button type="button" className="outline" onClick={() => runBulk('AutoOrder', { autoOrderStart: 10, autoOrderStep: 10 })}>
            Sıra 10,20,30…
          </button>
        </div>
      )}
    </div>
  );
}
