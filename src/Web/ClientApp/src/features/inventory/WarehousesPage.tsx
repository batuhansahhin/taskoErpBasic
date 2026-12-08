import { useEffect, useState, type FormEvent } from 'react';
import { CButton, CFormInput, CFormLabel } from '@coreui/react';
import { ClipboardList, Pencil, Plus, Trash2, Warehouse as WarehouseIcon } from 'lucide-react';
import { useNavigate } from 'react-router-dom';
import { panelPath } from '../../app/surfaces';
import { ErpFormDrawer, ErpListView, type ErpListColumn } from '../../shared/components/coreui';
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

  const save = async (event: FormEvent<HTMLFormElement>) => {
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
    { key: 'code', label: 'Kod', locked: true, render: row => <span className="tasko-code-link">{row.code}</span> },
    { key: 'name', label: 'Ad', locked: true, render: row => <strong>{row.name}</strong> },
  ];

  const visibleRows = rows.filter(row => matches(row, search.trim()));

  return (
    <>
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
        onRowClick={openEdit}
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

      <ErpFormDrawer
        visible={editor !== null}
        title={editor === 'new' ? 'Yeni Depo' : 'Depoyu Değiştir'}
        icon={<WarehouseIcon size={16} aria-hidden="true" />}
        formId="warehouse-form"
        onClose={close}
        onSubmit={save}
        error={formError}
        saving={saving}
      >
        <div>
          <CFormLabel htmlFor="warehouse-code">Depo Kodu</CFormLabel>
          <CFormInput
            id="warehouse-code"
            size="sm"
            maxLength={32}
            required
            value={draft.code}
            onChange={event => setDraft(current => ({ ...current, code: event.target.value }))}
          />
        </div>
        <div>
          <CFormLabel htmlFor="warehouse-name">Depo Adı</CFormLabel>
          <CFormInput
            id="warehouse-name"
            size="sm"
            maxLength={200}
            required
            value={draft.name}
            onChange={event => setDraft(current => ({ ...current, name: event.target.value }))}
          />
        </div>
      </ErpFormDrawer>
    </>
  );
}
