import { type FormEvent, useEffect, useState } from 'react';
import { CButton, CFormCheck, CFormInput, CFormLabel, CFormSelect } from '@coreui/react';
import { Clock, FolderTree, Megaphone, PackagePlus, Pencil, Plus, Power, Sparkles, Target, Trash2, X } from 'lucide-react';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import { errorText } from '../../shared/api/httpClient';
import {
  ErpFormShell,
  ErpListView,
  ErpStatusBadge,
  type ErpActiveFilterChip,
  type ErpFormExtraAction,
  type ErpFormTab,
  type ErpListColumn,
} from '../../shared/components/coreui';
import { EntityLookupModal, categoryLookupColumns, productLookupColumns } from '../../shared/components/EntityLookupModal';
import { oneOf, usePreference } from '../../shared/storage/preferences';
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

const channelLabels: Record<CampaignInput['channelScope'], string> = {
  B2COnly: 'B2C Vitrin',
  All: 'Tüm kanallar',
};

const discountLabels: Record<CampaignInput['discountType'], string> = {
  Percentage: 'Yüzde',
  FixedAmount: 'Sabit tutar',
  BuyXPayY: 'X al Y öde',
  CartThreshold: 'Sepet eşiği',
};

const targetLabels: Record<CampaignInput['targetMode'], string> = {
  SelectedProducts: 'Seçili ürünler',
  SelectedCategories: 'Seçili kategoriler',
  NewArrivals: 'Yeni gelenler',
  SlowMovingStock: 'Elde kalan stok',
};

const newForm = (): CampaignInput => ({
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
});

type StatusFilter = 'all' | 'active' | 'passive' | 'running';
const isStatusFilter = oneOf<StatusFilter>('all', 'active', 'passive', 'running');
const statusFilterLabels: Record<StatusFilter, string> = {
  all: 'Tümü',
  active: 'Aktif',
  passive: 'Pasif',
  running: 'Şu an geçerli',
};

function isRunning(row: Campaign, now = Date.now()) {
  return row.isActive && new Date(row.startsAt).getTime() <= now && new Date(row.endsAt).getTime() >= now;
}

function discountText(row: Campaign) {
  switch (row.discountType) {
    case 'Percentage': return `%${row.discountValue}`;
    case 'FixedAmount': return `${row.discountValue} TL`;
    case 'BuyXPayY': return `${row.buyQuantity ?? 3} al ${row.payQuantity ?? 2} öde`;
    case 'CartThreshold': return `${row.minCartAmount ?? 0} TL üzeri ${row.discountValue}`;
    default: return String(row.discountValue);
  }
}

function targetKey(target: CampaignTarget) {
  return `${target.stockCardId ?? ''}-${target.categoryId ?? ''}`;
}

export function CampaignsPage() {
  const { formDisplayMode } = useUiPreferences();
  const [statusFilter, setStatusFilter, resetStatusFilter] = usePreference<StatusFilter>('filters.campaigns.status', 'all', isStatusFilter);
  const [rows, setRows] = useState<Campaign[]>([]);
  const [search, setSearch] = useState('');
  const [editor, setEditor] = useState<'new' | Campaign | null>(null);
  const [tab, setTab] = useState('general');
  const [form, setForm] = useState<CampaignInput>(newForm);
  const [targets, setTargets] = useState<CampaignTarget[]>([]);
  const [products, setProducts] = useState<StockCardListItem[]>([]);
  const [categories, setCategories] = useState<StockCategoryItem[]>([]);
  const [lookup, setLookup] = useState<'product' | 'category' | null>(null);
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const load = () => listCampaigns().then(setRows).catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
    listStockCards().then(setProducts).catch(() => setProducts([]));
    listStockCategories().then(setCategories).catch(() => setCategories([]));
  }, []);

  const patch = (next: Partial<CampaignInput>) => setForm(current => ({ ...current, ...next }));

  const openNew = () => {
    setForm(newForm());
    setTargets([]);
    setFormError('');
    setMessage('');
    setTab('general');
    setEditor('new');
  };

  const openEdit = (row: Campaign) => {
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
    setFormError('');
    setMessage('');
    setTab('general');
    setEditor(row);
  };

  const close = () => {
    setEditor(null);
    setFormError('');
  };

  const toBody = (source: CampaignInput, list: CampaignTarget[]): CampaignInput => ({
    ...source,
    targets: list.map(target => ({ stockCardId: target.stockCardId, categoryId: target.categoryId })),
  });

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (!editor) return;
    setSaving(true);
    setFormError('');
    setMessage('');
    try {
      if (editor === 'new') await createCampaign(toBody(form, targets));
      else await updateCampaign(editor.id, toBody(form, targets));
      setMessage(`${form.name} kaydedildi.`);
      close();
      await load();
    } catch (reason) {
      setFormError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const remove = async (row: Campaign) => {
    if (!window.confirm(`${row.name} kampanyasını silmek istiyor musunuz?`)) return;
    setError('');
    setMessage('');
    try {
      await deleteCampaign(row.id);
      if (editor !== null && editor !== 'new' && editor.id === row.id) close();
      setMessage(`${row.name} silindi.`);
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const toggleActive = async (row: Campaign) => {
    setError('');
    setMessage('');
    try {
      await updateCampaign(row.id, toBody({
        name: row.name,
        channelScope: row.channelScope,
        discountType: row.discountType,
        discountValue: row.discountValue,
        buyQuantity: row.buyQuantity ?? undefined,
        payQuantity: row.payQuantity ?? undefined,
        minCartAmount: row.minCartAmount ?? undefined,
        targetMode: row.targetMode,
        startsAt: row.startsAt,
        endsAt: row.endsAt,
        isActive: !row.isActive,
        targets: [],
      }, row.targets));
      setMessage(`${row.name} ${row.isActive ? 'pasife alındı' : 'aktifleştirildi'}.`);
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

  const fillFrom = async (source: 'slow' | 'new') => {
    setFormError('');
    try {
      const helpers = source === 'slow' ? await listSlowMovingProducts(10) : await listNewArrivalProducts(15);
      patch({ targetMode: 'SelectedProducts' });
      setTargets(helpers.map(item => ({ stockCardId: item.stockCardId, stockCardCode: item.code, stockCardName: item.name })));
    } catch (reason) {
      setFormError(errorText(reason));
    }
  };

  const now = Date.now();
  const needle = search.trim().toLocaleLowerCase('tr-TR');
  const visibleRows = rows
    .filter(row => {
      if (statusFilter === 'active') return row.isActive;
      if (statusFilter === 'passive') return !row.isActive;
      if (statusFilter === 'running') return isRunning(row, now);
      return true;
    })
    .filter(row => !needle || row.name.toLocaleLowerCase('tr-TR').includes(needle));

  const activeFilters: ErpActiveFilterChip[] = statusFilter === 'all'
    ? []
    : [{ key: 'status', label: `Durum: ${statusFilterLabels[statusFilter]}`, onRemove: resetStatusFilter }];

  const columns: ErpListColumn<Campaign>[] = [
    { key: 'name', label: 'Ad', locked: true, render: row => <strong>{row.name}</strong> },
    { key: 'channel', label: 'Kanal', render: row => channelLabels[row.channelScope] ?? row.channelScope },
    { key: 'type', label: 'Tip', render: row => discountLabels[row.discountType] ?? row.discountType },
    { key: 'value', label: 'İndirim', render: row => discountText(row) },
    { key: 'target', label: 'Hedef', render: row => `${targetLabels[row.targetMode] ?? row.targetMode}${row.targets.length ? ` (${row.targets.length})` : ''}` },
    {
      key: 'period',
      label: 'Geçerlilik',
      render: row => `${new Date(row.startsAt).toLocaleDateString('tr-TR')} – ${new Date(row.endsAt).toLocaleDateString('tr-TR')}`,
    },
    {
      key: 'status',
      label: 'Durum',
      render: row => {
        if (!row.isActive) return <ErpStatusBadge tone="secondary" label="Pasif" />;
        if (isRunning(row, now)) return <ErpStatusBadge tone="success" label="Geçerli" />;
        return new Date(row.startsAt).getTime() > now
          ? <ErpStatusBadge tone="info" label="Başlamadı" />
          : <ErpStatusBadge tone="warning" label="Süresi doldu" />;
      },
    },
  ];

  const existing = editor !== null && editor !== 'new' ? editor : null;
  const targetsEditable = form.targetMode === 'SelectedProducts' || form.targetMode === 'SelectedCategories';

  const generalTab = (
    <div className="d-flex flex-column gap-3">
      <div>
        <CFormLabel htmlFor="campaign-name">Ad</CFormLabel>
        <CFormInput id="campaign-name" size="sm" required maxLength={200} value={form.name} onChange={event => patch({ name: event.target.value })} />
      </div>
      <div className="row g-3">
        <div className="col-sm-6">
          <CFormLabel htmlFor="campaign-channel">Kanal</CFormLabel>
          <CFormSelect id="campaign-channel" size="sm" value={form.channelScope} onChange={event => patch({ channelScope: event.target.value as CampaignInput['channelScope'] })}>
            {(Object.keys(channelLabels) as CampaignInput['channelScope'][]).map(key => <option key={key} value={key}>{channelLabels[key]}</option>)}
          </CFormSelect>
        </div>
        <div className="col-sm-6">
          <CFormLabel htmlFor="campaign-type">İndirim tipi</CFormLabel>
          <CFormSelect id="campaign-type" size="sm" value={form.discountType} onChange={event => patch({ discountType: event.target.value as CampaignInput['discountType'] })}>
            {(Object.keys(discountLabels) as CampaignInput['discountType'][]).map(key => <option key={key} value={key}>{discountLabels[key]}</option>)}
          </CFormSelect>
        </div>
      </div>
      <div className="row g-3">
        <div className="col-sm-4">
          <CFormLabel htmlFor="campaign-value">Değer</CFormLabel>
          <CFormInput id="campaign-value" size="sm" required type="number" min="0" step="0.01" value={form.discountValue} onChange={event => patch({ discountValue: Number(event.target.value || 0) })} />
        </div>
        {form.discountType === 'BuyXPayY' && (
          <>
            <div className="col-sm-4">
              <CFormLabel htmlFor="campaign-buy">Al</CFormLabel>
              <CFormInput id="campaign-buy" size="sm" type="number" min="1" value={form.buyQuantity ?? 3} onChange={event => patch({ buyQuantity: Number(event.target.value || 0) })} />
            </div>
            <div className="col-sm-4">
              <CFormLabel htmlFor="campaign-pay">Öde</CFormLabel>
              <CFormInput id="campaign-pay" size="sm" type="number" min="0" value={form.payQuantity ?? 2} onChange={event => patch({ payQuantity: Number(event.target.value || 0) })} />
            </div>
          </>
        )}
        {form.discountType === 'CartThreshold' && (
          <div className="col-sm-8">
            <CFormLabel htmlFor="campaign-min-cart">Min. sepet (TL)</CFormLabel>
            <CFormInput id="campaign-min-cart" size="sm" type="number" min="0" step="0.01" value={form.minCartAmount ?? 0} onChange={event => patch({ minCartAmount: Number(event.target.value || 0) })} />
          </div>
        )}
      </div>
    </div>
  );

  const detailTab = (
    <div className="d-flex flex-column gap-3">
      <div className="row g-3">
        <div className="col-sm-6">
          <CFormLabel htmlFor="campaign-start">Başlangıç</CFormLabel>
          <CFormInput id="campaign-start" size="sm" required type="datetime-local" value={toLocal(form.startsAt)} onChange={event => patch({ startsAt: fromLocal(event.target.value) })} />
        </div>
        <div className="col-sm-6">
          <CFormLabel htmlFor="campaign-end">Bitiş</CFormLabel>
          <CFormInput id="campaign-end" size="sm" required type="datetime-local" value={toLocal(form.endsAt)} onChange={event => patch({ endsAt: fromLocal(event.target.value) })} />
        </div>
      </div>
      <CFormCheck id="campaign-active" label="Aktif" checked={form.isActive} onChange={event => patch({ isActive: event.target.checked })} />
    </div>
  );

  const targetsTab = (
    <div className="d-flex flex-column gap-3">
      <div>
        <CFormLabel htmlFor="campaign-target-mode">Hedef</CFormLabel>
        <CFormSelect id="campaign-target-mode" size="sm" value={form.targetMode} onChange={event => patch({ targetMode: event.target.value as CampaignInput['targetMode'] })}>
          {(Object.keys(targetLabels) as CampaignInput['targetMode'][]).map(key => <option key={key} value={key}>{targetLabels[key]}</option>)}
        </CFormSelect>
      </div>
      {targetsEditable ? (
        <>
          <div className="d-flex flex-wrap gap-2">
            {form.targetMode === 'SelectedProducts' && (
              <>
                <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setLookup('product')}>
                  <PackagePlus size={14} aria-hidden="true" />
                  <span>Ürün Ekle</span>
                </CButton>
                <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => fillFrom('slow')}>
                  <Clock size={14} aria-hidden="true" />
                  <span>Elde Kalanlar (stok &gt; 10)</span>
                </CButton>
                <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => fillFrom('new')}>
                  <Sparkles size={14} aria-hidden="true" />
                  <span>Son 15 Günde Eklenenler</span>
                </CButton>
              </>
            )}
            {form.targetMode === 'SelectedCategories' && (
              <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setLookup('category')}>
                <FolderTree size={14} aria-hidden="true" />
                <span>Kategori Ekle</span>
              </CButton>
            )}
          </div>
          <ul className="list-unstyled d-flex flex-column gap-1 mb-0" id="campaign-targets">
            {targets.length === 0 && <li className="text-body-secondary small">Henüz hedef eklenmedi.</li>}
            {targets.map(target => (
              <li key={targetKey(target)} className="d-flex align-items-center justify-content-between gap-2 border-bottom py-1">
                <span>
                  <span className="tasko-code-link">{target.stockCardCode ?? target.categoryCode}</span>
                  {' '}
                  {target.stockCardName ?? target.categoryName}
                </span>
                <CButton
                  type="button"
                  size="sm"
                  color="link"
                  className="text-body-secondary p-0"
                  aria-label="Hedeften çıkar"
                  onClick={() => setTargets(current => current.filter(item => item !== target))}
                >
                  <X size={14} aria-hidden="true" />
                </CButton>
              </li>
            ))}
          </ul>
        </>
      ) : (
        <small className="text-body-secondary">Bu hedef türünde ürünler sistem tarafından otomatik belirlenir.</small>
      )}
    </div>
  );

  const tabs: ErpFormTab[] = [
    { key: 'general', label: 'Genel Bilgiler', content: generalTab },
    { key: 'detail', label: 'Detay Bilgiler', content: detailTab },
    { key: 'targets', label: `Hedefler${targets.length ? ` (${targets.length})` : ''}`, icon: <Target size={15} aria-hidden="true" />, content: targetsTab },
  ];

  const extraActions: ErpFormExtraAction[] = existing
    ? [{ key: 'delete', label: 'Kampanyayı Sil', icon: <Trash2 size={14} aria-hidden="true" />, danger: true, onClick: () => remove(existing) }]
    : [];

  const showList = editor === null || formDisplayMode === 'drawer';

  return (
    <>
      {showList && (
        <ErpListView
          storageKey="campaigns"
          tableId="campaigns"
          searchId="campaign-search"
          icon={<Megaphone size={20} strokeWidth={2.1} />}
          title="Kampanyalar"
          subtitle="Vitrin ve kanal indirimleri, X al Y öde, sepet eşiği kampanyaları"
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Kampanya adı ara..."
          onSearchChange={setSearch}
          drawerFilters={(
            <div>
              <CFormLabel htmlFor="campaign-filter-status">Durum</CFormLabel>
              <CFormSelect id="campaign-filter-status" size="sm" value={statusFilter} onChange={event => setStatusFilter(event.target.value as StatusFilter)}>
                {(Object.keys(statusFilterLabels) as StatusFilter[]).map(key => <option key={key} value={key}>{statusFilterLabels[key]}</option>)}
              </CFormSelect>
            </div>
          )}
          activeFilters={activeFilters}
          onResetFilters={resetStatusFilter}
          headerActions={(
            <CButton id="campaign-new" type="button" size="sm" color="primary" onClick={openNew}>
              <Plus size={14} aria-hidden="true" />
              <span>Yeni Kampanya</span>
            </CButton>
          )}
          columns={columns}
          rows={visibleRows}
          rowKey={row => row.id}
          onRowClick={openEdit}
          emptyText="Kampanya yok."
          rowActions={row => [
            { key: 'edit', label: 'Değiştir', icon: <Pencil size={14} aria-hidden="true" />, onClick: () => openEdit(row) },
            { key: 'toggle', label: row.isActive ? 'Pasife Al' : 'Aktifleştir', icon: <Power size={14} aria-hidden="true" />, onClick: () => toggleActive(row) },
            { type: 'divider', key: 'div-1' },
            { key: 'delete', label: 'Sil', icon: <Trash2 size={14} aria-hidden="true" />, danger: true, onClick: () => remove(row) },
          ]}
        />
      )}

      <ErpFormShell
        visible={editor !== null}
        icon={<Megaphone size={18} aria-hidden="true" />}
        breadcrumb={['Stok Yönetimi', 'Kampanyalar']}
        title={existing ? existing.name : 'Yeni Kampanya'}
        subtitle={existing ? `${channelLabels[existing.channelScope]} · ${discountText(existing)}` : 'Kanal, indirim ve hedef ürünleri tanımlayın.'}
        statusBadge={existing ? (existing.isActive ? { tone: 'success', label: 'Aktif' } : { tone: 'secondary', label: 'Pasif' }) : undefined}
        tabs={tabs}
        activeTab={tab}
        onTabChange={setTab}
        formId="campaign-form"
        saveButtonId="campaign-save"
        onClose={close}
        onSubmit={submit}
        error={formError}
        saving={saving}
        extraActions={extraActions}
      />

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
    </>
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
