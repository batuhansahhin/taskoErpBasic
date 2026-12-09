import { type FormEvent, useEffect, useState } from 'react';
import { CFormCheck, CFormInput, CFormLabel, CFormSelect } from '@coreui/react';
import { Eye, EyeOff, LayoutGrid, Pencil } from 'lucide-react';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import { errorText } from '../../shared/api/httpClient';
import {
  ErpFormShell,
  ErpListView,
  ErpStatusBadge,
  type ErpActiveFilterChip,
  type ErpListColumn,
} from '../../shared/components/coreui';
import { oneOf, usePreference } from '../../shared/storage/preferences';
import {
  listB2CStorefrontCategories,
  saveB2CStorefrontCategory,
  type B2CStorefrontCategory,
} from './api/b2cAdminApi';

type VisibilityFilter = 'all' | 'visible' | 'hidden';
const isVisibilityFilter = oneOf<VisibilityFilter>('all', 'visible', 'hidden');

function matches(row: B2CStorefrontCategory, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.code, row.name, row.collectionBadge ?? ''].some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

export function B2CStorefrontCategoriesPage() {
  const { formDisplayMode } = useUiPreferences();
  const [visibility, setVisibility, resetVisibility] = usePreference<VisibilityFilter>('filters.b2cCategories.visibility', 'all', isVisibilityFilter);
  const [rows, setRows] = useState<B2CStorefrontCategory[]>([]);
  const [search, setSearch] = useState('');
  const [editor, setEditor] = useState<B2CStorefrontCategory | null>(null);
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const load = () => listB2CStorefrontCategories()
    .then(setRows)
    .catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
  }, []);

  const persist = async (row: B2CStorefrontCategory) => {
    const saved = await saveB2CStorefrontCategory(row.id, {
      isVisibleOnB2C: row.isVisibleOnB2C,
      b2CMenuOrder: Number(row.b2CMenuOrder || 0),
      b2CDisplayName: row.collectionBadge || row.b2CDisplayName || null,
      showAsCollectionBubble: Boolean(row.collectionBadge),
      collectionBadge: row.collectionBadge || null,
    });
    setRows(current => current.map(item => (item.id === row.id ? saved : item)));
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

  const toggleVisible = async (row: B2CStorefrontCategory) => {
    setError('');
    setMessage('');
    try {
      await persist({ ...row, isVisibleOnB2C: !row.isVisibleOnB2C });
      setMessage(`${row.name} ${row.isVisibleOnB2C ? 'vitrinden gizlendi' : 'vitrinde gösteriliyor'}.`);
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const patch = (next: Partial<B2CStorefrontCategory>) => setEditor(current => (current ? { ...current, ...next } : current));

  const visibleRows = rows
    .filter(row => visibility === 'all' || (visibility === 'visible') === row.isVisibleOnB2C)
    .filter(row => matches(row, search.trim()));

  const activeFilters: ErpActiveFilterChip[] = visibility === 'all'
    ? []
    : [{ key: 'visibility', label: `Vitrin: ${visibility === 'visible' ? 'Görünür' : 'Gizli'}`, onRemove: resetVisibility }];

  const columns: ErpListColumn<B2CStorefrontCategory>[] = [
    { key: 'code', label: 'Kod', locked: true, render: row => <span className="tasko-code-link">{row.code}</span> },
    { key: 'name', label: 'Ad', locked: true, render: row => <strong>{row.name}</strong> },
    { key: 'products', label: 'Ürün', align: 'end', render: row => row.productCount },
    {
      key: 'visible',
      label: 'Vitrinde',
      render: row => (row.isVisibleOnB2C ? <ErpStatusBadge tone="success" label="Görünür" /> : <ErpStatusBadge tone="secondary" label="Gizli" />),
    },
    { key: 'order', label: 'Menü Sırası', align: 'end', render: row => row.b2CMenuOrder },
    { key: 'badge', label: 'Koleksiyon Balonu', render: row => row.collectionBadge || '—' },
  ];

  const showList = editor === null || formDisplayMode === 'drawer';

  return (
    <>
      {showList && (
        <ErpListView
          storageKey="b2cStorefrontCategories"
          tableId="b2c-storefront-categories"
          searchId="b2c-category-search"
          icon={<LayoutGrid size={20} strokeWidth={2.1} />}
          title="Vitrin Kategorileri"
          subtitle="Kategorilerin vitrin görünürlüğü, menü sırası ve koleksiyon balonu"
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Kod, ad veya balon ara..."
          onSearchChange={setSearch}
          drawerFilters={(
            <div>
              <CFormLabel htmlFor="b2c-category-visibility">Vitrin durumu</CFormLabel>
              <CFormSelect id="b2c-category-visibility" size="sm" value={visibility} onChange={event => setVisibility(event.target.value as VisibilityFilter)}>
                <option value="all">Tümü</option>
                <option value="visible">Görünür</option>
                <option value="hidden">Gizli</option>
              </CFormSelect>
            </div>
          )}
          activeFilters={activeFilters}
          onResetFilters={resetVisibility}
          columns={columns}
          rows={visibleRows}
          rowKey={row => row.id}
          onRowClick={row => { setFormError(''); setEditor(row); }}
          emptyText="Kategori yok."
          rowActions={row => [
            { key: 'edit', label: 'Değiştir', icon: <Pencil size={14} aria-hidden="true" />, onClick: () => { setFormError(''); setEditor(row); } },
            {
              key: 'toggle',
              label: row.isVisibleOnB2C ? 'Vitrinden Gizle' : 'Vitrinde Göster',
              icon: row.isVisibleOnB2C ? <EyeOff size={14} aria-hidden="true" /> : <Eye size={14} aria-hidden="true" />,
              onClick: () => toggleVisible(row),
            },
          ]}
        />
      )}

      <ErpFormShell
        visible={editor !== null}
        icon={<LayoutGrid size={18} aria-hidden="true" />}
        breadcrumb={['B2C Vitrin', 'Vitrin Kategorileri']}
        title={editor?.name ?? 'Kategori'}
        subtitle={editor ? `${editor.productCount} ürün` : undefined}
        codeBadge={editor?.code}
        formId="b2c-category-form"
        saveButtonId="b2c-category-save"
        onClose={() => setEditor(null)}
        onSubmit={save}
        error={formError}
        saving={saving}
        generalTab={editor && (
          <div className="d-flex flex-column gap-3">
            <CFormCheck
              id="b2c-category-visible"
              label="Vitrinde göster"
              checked={editor.isVisibleOnB2C}
              onChange={event => patch({ isVisibleOnB2C: event.target.checked })}
            />
            <div>
              <CFormLabel htmlFor="b2c-category-order">Menü sırası</CFormLabel>
              <CFormInput
                id="b2c-category-order"
                size="sm"
                type="number"
                min="0"
                value={editor.b2CMenuOrder}
                onChange={event => patch({ b2CMenuOrder: Number(event.target.value || 0) })}
              />
            </div>
          </div>
        )}
        detailTab={editor && (
          <div className="d-flex flex-column gap-2">
            <CFormLabel htmlFor="b2c-category-badge" className="mb-0">Koleksiyon balonu</CFormLabel>
            <CFormInput
              id="b2c-category-badge"
              size="sm"
              maxLength={40}
              placeholder="Yeni / Hediye / İndirim"
              value={editor.collectionBadge || ''}
              onChange={event => patch({ collectionBadge: event.target.value })}
            />
            <small className="text-body-secondary">Doluysa kategori vitrinde koleksiyon balonu olarak gösterilir.</small>
          </div>
        )}
      />
    </>
  );
}
