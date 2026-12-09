import { useEffect, useState, type FormEvent } from 'react';
import { CButton, CCol, CFormInput, CFormLabel, CRow } from '@coreui/react';
import { ClipboardList, Pencil, Plus, Trash2, Warehouse as WarehouseIcon } from 'lucide-react';
import { useNavigate } from 'react-router-dom';
import { panelPath } from '../../app/surfaces';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import {
  type ErpFormExtraAction,
  ErpFormShell,
  type ErpListColumn,
  ErpListView,
} from '../../shared/components/coreui';
import { errorText } from '../../shared/api/httpClient';
import { createWarehouse, deleteWarehouse, listWarehouses, updateWarehouse, type Warehouse } from './api/inventoryApi';

type WarehouseDraft = { code: string; name: string };

const blank: WarehouseDraft = { code: '', name: '' };

function matches(row: Warehouse, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.code, row.name].some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

export function WarehousesPage() {
  const navigate = useNavigate();
  const { formDisplayMode } = useUiPreferences();
  const [rows, setRows] = useState<Warehouse[]>([]);
  const [search, setSearch] = useState('');
  const [editor, setEditor] = useState<'new' | Warehouse | null>(null);
  const [draft, setDraft] = useState<WarehouseDraft>(blank);
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const load = () => listWarehouses().then(setRows).catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
  }, []);

  const openNew = () => {
    setDraft(blank);
    setFormError('');
    setMessage('');
    setEditor('new');
  };

  const openEdit = (row: Warehouse) => {
    setDraft({ code: row.code, name: row.name });
    setFormError('');
    setMessage('');
    setEditor(row);
  };

  const close = () => {
    setEditor(null);
    setDraft(blank);
    setFormError('');
  };

  const save = async (event: FormEvent) => {
    event.preventDefault();
    if (!editor) return;
    setSaving(true);
    setFormError('');
    try {
      if (editor === 'new') {
        await createWarehouse(draft);
        setMessage('Depo eklendi.');
      } else {
        await updateWarehouse(editor.id, draft);
        setMessage('Depo güncellendi.');
      }
      close();
      await load();
    } catch (reason) {
      setFormError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const remove = async (row: Warehouse) => {
    if (!window.confirm(`${row.code} — ${row.name} deposunu silmek istiyor musunuz?`)) return;
    setError('');
    setMessage('');
    try {
      await deleteWarehouse(row.id);
      setMessage('Depo silindi.');
      if (editor !== 'new' && editor?.id === row.id) close();
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const columns: ErpListColumn<Warehouse>[] = [
    {
      key: 'code',
      label: 'Kod',
      locked: true,
      render: row => <span className="tasko-code-link">{row.code}</span>,
      sortValue: row => row.code,
      filter: { type: 'text', value: row => row.code },
    },
    {
      key: 'name',
      label: 'Ad',
      locked: true,
      render: row => <strong>{row.name}</strong>,
      sortValue: row => row.name,
      filter: { type: 'text', value: row => row.name },
    },
  ];

  const visibleRows = rows.filter(row => matches(row, search.trim()));
  const showList = editor === null || formDisplayMode === 'drawer';

  const extraActions: ErpFormExtraAction[] = editor && editor !== 'new'
    ? [
        {
          key: 'movements',
          label: 'Stok Hareket Listesi',
          icon: <ClipboardList size={14} aria-hidden="true" />,
          onClick: () => navigate(`${panelPath('/stok/defter')}?depo=${editor.id}`),
        },
        {
          key: 'delete',
          label: 'Depoyu Sil',
          icon: <Trash2 size={14} aria-hidden="true" />,
          danger: true,
          onClick: () => remove(editor),
        },
      ]
    : [];

  return (
    <>
      {showList && (
        <ErpListView
          storageKey="warehouses"
          tableId="warehouse-list"
          searchId="warehouse-search"
          icon={<WarehouseIcon size={20} strokeWidth={2.1} />}
          title="Depolar"
          subtitle="Stok takibi yapılan depo ve şube tanımları"
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Depo kodu veya adı ara..."
          onSearchChange={setSearch}
          headerActions={(
            <CButton id="warehouse-new" type="button" size="sm" color="primary" onClick={openNew}>
              <Plus size={14} aria-hidden="true" />
              <span>Yeni Depo</span>
            </CButton>
          )}
          columns={columns}
          rows={visibleRows}
          rowKey={row => row.id}
          exportFileName="depolar"
          emptyText="Depo bulunamadı."
          rowActions={row => [
            { key: 'edit', label: 'Değiştir', icon: <Pencil size={14} aria-hidden="true" />, onClick: () => openEdit(row) },
            { key: 'delete', label: 'Sil', icon: <Trash2 size={14} aria-hidden="true" />, danger: true, onClick: () => remove(row) },
            { type: 'divider', key: 'div-1' },
            {
              key: 'movements',
              label: 'Stok Hareket Listesi',
              icon: <ClipboardList size={14} aria-hidden="true" />,
              onClick: () => navigate(`${panelPath('/stok/defter')}?depo=${row.id}`),
            },
          ]}
        />
      )}

      <ErpFormShell
        visible={editor !== null}
        icon={<WarehouseIcon size={18} aria-hidden="true" />}
        breadcrumb={['Stok Yönetimi', 'Depolar']}
        title={editor === 'new' ? 'Yeni Depo' : editor?.name ?? 'Depo'}
        subtitle={editor === 'new' ? 'Yeni depo kartı oluşturun.' : 'Depo kod ve ad bilgilerini güncelleyin.'}
        codeBadge={editor && editor !== 'new' ? editor.code : undefined}
        formId="warehouse-form"
        saveButtonId="warehouse-save"
        onClose={close}
        onSubmit={save}
        error={formError}
        saving={saving}
        extraActions={extraActions}
        generalTab={(
          <CRow className="g-3">
            <CCol md={4}>
              <CFormLabel htmlFor="warehouse-code">Depo Kodu</CFormLabel>
              <CFormInput
                id="warehouse-code"
                size="sm"
                maxLength={32}
                required
                value={draft.code}
                onChange={event => setDraft(current => ({ ...current, code: event.target.value }))}
              />
            </CCol>
            <CCol md={8}>
              <CFormLabel htmlFor="warehouse-name">Depo Adı</CFormLabel>
              <CFormInput
                id="warehouse-name"
                size="sm"
                maxLength={200}
                required
                value={draft.name}
                onChange={event => setDraft(current => ({ ...current, name: event.target.value }))}
              />
            </CCol>
          </CRow>
        )}
        detailTab={(
          <div className="d-flex flex-column gap-3">
            <p className="small text-body-secondary mb-0">
              Depo kodu tüm stok giriş/çıkış fişlerinde, sayım farklarında ve depolar arası transferlerde referans olarak kullanılır. Hareket görmüş depolar silinemez.
            </p>
            {editor && editor !== 'new' && (
              <div>
                <CButton
                  type="button"
                  size="sm"
                  color="light"
                  className="tasko-btn-outline"
                  onClick={() => navigate(`${panelPath('/stok/defter')}?depo=${editor.id}`)}
                >
                  <ClipboardList size={14} className="me-1" aria-hidden="true" />
                  Bu Deponun Stok Hareketlerini Aç
                </CButton>
              </div>
            )}
          </div>
        )}
      />
    </>
  );
}
