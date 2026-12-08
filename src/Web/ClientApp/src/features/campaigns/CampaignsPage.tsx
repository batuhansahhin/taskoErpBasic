import { useEffect, useState, type FormEvent } from 'react';
import { errorText } from '../../shared/api/httpClient';
import { EntityLookupModal, categoryLookupColumns, productLookupColumns } from '../../shared/components/EntityLookupModal';
import {
  type StockCardListItem,
  type StockCategoryItem,
  listStockCards,
  listStockCategories,
} from '../inventory/api/inventoryApi';
import {
  createCampaign,
  deleteCampaign,
  listCampaigns,
  listNewArrivalProducts,
  listSlowMovingProducts,
  updateCampaign,
  type Campaign,
  type CampaignInput,
  type CampaignTarget,
} from './api/campaignsApi';

const emptyForm: CampaignInput = {
  name: '',
  channelScope: 'B2COnly',
  discountType: 'Percentage',
  discountValue: 10,
  buyQuantity: 3,
  payQuantity: 2,
  minCartAmount: 500,
  targetMode: 'SelectedProducts',
  startsAt: new Date().toISOString(),
  endsAt: new Date(Date.now() + 7 * 86400000).toISOString(),
  isActive: true,
  targets: [],
};

export function CampaignsPage() {
  const [rows, setRows] = useState<Campaign[]>([]);
  const [form, setForm] = useState<CampaignInput>(emptyForm);
  const [editId, setEditId] = useState<number | null>(null);
  const [targets, setTargets] = useState<CampaignTarget[]>([]);
  const [products, setProducts] = useState<StockCardListItem[]>([]);
  const [categories, setCategories] = useState<StockCategoryItem[]>([]);
  const [lookup, setLookup] = useState<'product' | 'category' | null>(null);
  const [error, setError] = useState('');
  const [saved, setSaved] = useState('');

  const load = () => listCampaigns().then(setRows).catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
    listStockCards().then(setProducts).catch(() => setProducts([]));
    listStockCategories().then(setCategories).catch(() => setCategories([]));
  }, []);

  const reset = () => {
    setEditId(null);
    setForm(emptyForm);
    setTargets([]);
  };

  const edit = (row: Campaign) => {
    setEditId(row.id);
    setForm({
      name: row.name,
      channelScope: row.channelScope,
      discountType: row.discountType,
      discountValue: row.discountValue,
      buyQuantity: row.buyQuantity ?? 3,
      payQuantity: row.payQuantity ?? 2,
      minCartAmount: row.minCartAmount ?? 500,
      targetMode: row.targetMode,
      startsAt: row.startsAt,
      endsAt: row.endsAt,
      isActive: row.isActive,
      targets: row.targets.map(target => ({ stockCardId: target.stockCardId, categoryId: target.categoryId })),
    });
    setTargets(row.targets);
  };

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setError('');
    setSaved('');
    const body: CampaignInput = {
      ...form,
      targets: targets.map(target => ({ stockCardId: target.stockCardId, categoryId: target.categoryId })),
    };
    try {
      if (editId) await updateCampaign(editId, body);
      else await createCampaign(body);
      setSaved('Kampanya kaydedildi.');
      reset();
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const addProduct = (row: StockCardListItem) => {
    if (targets.some(target => target.stockCardId === row.id)) return;
    setTargets(current => [...current, { stockCardId: row.id, stockCardCode: row.code, stockCardName: row.name }]);
  };

  const addCategory = (row: StockCategoryItem) => {
    if (targets.some(target => target.categoryId === row.id)) return;
    setTargets(current => [...current, { categoryId: row.id, categoryCode: row.code, categoryName: row.name }]);
  };

  const fillSlowMoving = async () => {
    setError('');
    try {
      const helpers = await listSlowMovingProducts(10);
      setForm(current => ({ ...current, targetMode: 'SelectedProducts' }));
      setTargets(helpers.map(item => ({
        stockCardId: item.stockCardId,
        stockCardCode: item.code,
        stockCardName: item.name,
      })));
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const fillNewArrivals = async () => {
    setError('');
    try {
      const helpers = await listNewArrivalProducts(15);
      setForm(current => ({ ...current, targetMode: 'SelectedProducts' }));
      setTargets(helpers.map(item => ({
        stockCardId: item.stockCardId,
        stockCardCode: item.code,
        stockCardName: item.name,
      })));
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  return (
    <div>
      <h2>Kampanyalar</h2>
      {error && <p role="alert">{error}</p>}
      {saved && <p>{saved}</p>}
      <div className="table-scroll">
        <table id="campaigns">
          <thead>
            <tr>
              <th>Ad</th>
              <th>Kanal</th>
              <th>Tip</th>
              <th>Değer</th>
              <th>Hedef</th>
              <th>Aktif</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            {rows.length === 0 && <tr><td colSpan={7}>Kampanya yok.</td></tr>}
            {rows.map(row => (
              <tr key={row.id}>
                <td>{row.name}</td>
                <td>{row.channelScope}</td>
                <td>{row.discountType}</td>
                <td>{row.discountValue}</td>
                <td>{row.targetMode}</td>
                <td>{row.isActive ? 'Evet' : 'Hayır'}</td>
                <td>
                  <button type="button" className="secondary" onClick={() => edit(row)}>Düzenle</button>
                  <button
                    type="button"
                    className="secondary"
                    onClick={async () => {
                      await deleteCampaign(row.id);
                      await load();
                    }}
                  >
                    Sil
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <form onSubmit={submit}>
        <h3>{editId ? 'Kampanyayı güncelle' : 'Yeni kampanya'}</h3>
        <label>
          Ad
          <input required maxLength={200} value={form.name} onChange={event => setForm(current => ({ ...current, name: event.target.value }))} />
        </label>
        <label>
          Kanal
          <select value={form.channelScope} onChange={event => setForm(current => ({ ...current, channelScope: event.target.value as CampaignInput['channelScope'] }))}>
            <option value="B2COnly">B2C Vitrin</option>
            <option value="All">Her İkisi</option>
          </select>
        </label>
        <label>
          İndirim tipi
          <select value={form.discountType} onChange={event => setForm(current => ({ ...current, discountType: event.target.value as CampaignInput['discountType'] }))}>
            <option value="Percentage">Yüzde</option>
            <option value="FixedAmount">Sabit tutar</option>
            <option value="BuyXPayY">X al Y öde</option>
            <option value="CartThreshold">Sepet eşiği</option>
          </select>
        </label>
        <label>
          Değer
          <input required type="number" min="0" step="0.01" value={form.discountValue} onChange={event => setForm(current => ({ ...current, discountValue: Number(event.target.value || 0) }))} />
        </label>
        {form.discountType === 'BuyXPayY' && (
          <>
            <label>
              Al
              <input type="number" min="1" value={form.buyQuantity ?? 3} onChange={event => setForm(current => ({ ...current, buyQuantity: Number(event.target.value || 0) }))} />
            </label>
            <label>
              Öde
              <input type="number" min="0" value={form.payQuantity ?? 2} onChange={event => setForm(current => ({ ...current, payQuantity: Number(event.target.value || 0) }))} />
            </label>
          </>
        )}
        {form.discountType === 'CartThreshold' && (
          <label>
            Min. sepet
            <input type="number" min="0" step="0.01" value={form.minCartAmount ?? 0} onChange={event => setForm(current => ({ ...current, minCartAmount: Number(event.target.value || 0) }))} />
          </label>
        )}
        <label>
          Hedef
          <select value={form.targetMode} onChange={event => setForm(current => ({ ...current, targetMode: event.target.value as CampaignInput['targetMode'] }))}>
            <option value="SelectedProducts">Seçili ürünler</option>
            <option value="SelectedCategories">Seçili kategoriler</option>
            <option value="NewArrivals">Yeni gelenler</option>
            <option value="SlowMovingStock">Elde kalan stok</option>
          </select>
        </label>
        <label>
          Başlangıç
          <input required type="datetime-local" value={toLocal(form.startsAt)} onChange={event => setForm(current => ({ ...current, startsAt: fromLocal(event.target.value) }))} />
        </label>
        <label>
          Bitiş
          <input required type="datetime-local" value={toLocal(form.endsAt)} onChange={event => setForm(current => ({ ...current, endsAt: fromLocal(event.target.value) }))} />
        </label>
        <label>
          <input type="checkbox" checked={form.isActive} onChange={event => setForm(current => ({ ...current, isActive: event.target.checked }))} />
          Aktif
        </label>

        {(form.targetMode === 'SelectedProducts' || form.targetMode === 'SelectedCategories') && (
          <div>
            <div className="credential-actions">
              {form.targetMode === 'SelectedProducts' && (
                <>
                  <button type="button" onClick={() => setLookup('product')}>Ürün seç</button>
                  <button type="button" className="secondary" onClick={fillSlowMoving}>Elde Kalan Ürünleri Getir (Stok &gt; 10)</button>
                  <button type="button" className="secondary" onClick={fillNewArrivals}>Son 15 Günde Eklenenleri Getir</button>
                </>
              )}
              {form.targetMode === 'SelectedCategories' && (
                <button type="button" onClick={() => setLookup('category')}>Kategori seç</button>
              )}
            </div>
            <ul>
              {targets.map(target => (
                <li key={`${target.stockCardId || ''}-${target.categoryId || ''}`}>
                  {target.stockCardCode ? `${target.stockCardCode} ${target.stockCardName}` : `${target.categoryCode} ${target.categoryName}`}
                  <button
                    type="button"
                    className="secondary"
                    onClick={() => setTargets(current => current.filter(item => item !== target))}
                  >
                    Çıkar
                  </button>
                </li>
              ))}
            </ul>
          </div>
        )}

        <button type="submit">Kaydet</button>
        {editId && <button type="button" className="secondary" onClick={reset}>Yeni</button>}
      </form>

      {lookup === 'product' && (
        <EntityLookupModal
          title="Ürün seç"
          rows={products}
          columns={productLookupColumns}
          rowKey={row => row.id}
          searchText={row => `${row.code} ${row.name}`}
          onClose={() => setLookup(null)}
          onConfirm={row => {
            addProduct(row);
            setLookup(null);
          }}
        />
      )}
      {lookup === 'category' && (
        <EntityLookupModal
          title="Kategori seç"
          rows={categories}
          columns={categoryLookupColumns}
          rowKey={row => row.id}
          searchText={row => `${row.code} ${row.name}`}
          onClose={() => setLookup(null)}
          onConfirm={row => {
            addCategory(row);
            setLookup(null);
          }}
        />
      )}
    </div>
  );
}

function toLocal(value: string) {
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return '';
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

function fromLocal(value: string) {
  return new Date(value).toISOString();
}
