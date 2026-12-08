import { useEffect, useState, type FormEvent } from 'react';
import {
  CAlert,
  CButton,
  CCard,
  CCardBody,
  CCol,
  CFormInput,
  CFormLabel,
  CRow,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { Trash2, Warehouse as WarehouseIcon } from 'lucide-react';
import { ErpPageHeader } from '../../shared/components/coreui';
import { errorText } from '../../shared/api/httpClient';
import { createWarehouse, deleteWarehouse, listWarehouses, updateWarehouse, type Warehouse } from './api/inventoryApi';

const blank = { code: '', name: '' };

export function WarehousesPage() {
  const [rows, setRows] = useState<Warehouse[]>([]);
  const [draft, setDraft] = useState(blank);
  const [editingId, setEditingId] = useState<number | null>(null);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const load = () => listWarehouses().then(setRows).catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
  }, []);

  const edit = (row: Warehouse) => {
    setEditingId(row.id);
    setDraft({ code: row.code, name: row.name });
    setError('');
    setMessage('');
  };

  const reset = () => {
    setEditingId(null);
    setDraft(blank);
  };

  const save = async (event: FormEvent) => {
    event.preventDefault();
    setSaving(true);
    setError('');
    setMessage('');
    try {
      if (editingId) {
        await updateWarehouse(editingId, draft);
        setMessage('Depo güncellendi.');
      } else {
        await createWarehouse(draft);
        setMessage('Depo eklendi.');
      }
      reset();
      await load();
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const remove = async (row: Warehouse) => {
    if (!window.confirm(`${row.code} deposunu silmek istiyor musunuz?`)) return;
    setError('');
    try {
      await deleteWarehouse(row.id);
      setMessage('Depo silindi.');
      if (editingId === row.id) reset();
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  return (
    <div className="d-flex flex-column gap-3">
      <ErpPageHeader
        icon={<WarehouseIcon size={20} strokeWidth={2.1} />}
        title="Depolar"
        subtitle="Stok takibi yapılan depo ve şube tanımları"
      />

      {error && <CAlert color="danger" className="mb-0">{error}</CAlert>}
      {message && <CAlert color="success" className="mb-0">{message}</CAlert>}

      <CCard className="tasko-cui-card">
        <CCardBody>
          <form id="warehouse-form" onSubmit={save}>
            <CRow className="g-3 align-items-end">
              <CCol md={4}>
                <CFormLabel htmlFor="warehouse-code">Depo Kodu</CFormLabel>
                <CFormInput
                  id="warehouse-code"
                  maxLength={32}
                  required
                  value={draft.code}
                  onChange={event => setDraft(current => ({ ...current, code: event.target.value }))}
                />
              </CCol>
              <CCol md={5}>
                <CFormLabel htmlFor="warehouse-name">Depo Adı</CFormLabel>
                <CFormInput
                  id="warehouse-name"
                  maxLength={200}
                  required
                  value={draft.name}
                  onChange={event => setDraft(current => ({ ...current, name: event.target.value }))}
                />
              </CCol>
              <CCol md={3} className="d-flex gap-2">
                <CButton type="submit" color="primary" disabled={saving}>
                  {editingId ? 'Güncelle' : 'Ekle'}
                </CButton>
                {editingId && (
                  <CButton type="button" color="light" className="tasko-btn-outline" onClick={reset}>
                    Vazgeç
                  </CButton>
                )}
              </CCol>
            </CRow>
          </form>
        </CCardBody>
      </CCard>

      <CCard className="tasko-cui-card">
        <CTable hover responsive className="tasko-cui-table mb-0" id="warehouse-list">
          <CTableHead>
            <CTableRow>
              <CTableHeaderCell>Kod</CTableHeaderCell>
              <CTableHeaderCell>Ad</CTableHeaderCell>
              <CTableHeaderCell className="text-end">İşlemler</CTableHeaderCell>
            </CTableRow>
          </CTableHead>
          <CTableBody>
            {rows.length === 0 && (
              <CTableRow>
                <CTableDataCell colSpan={3} className="text-center text-body-secondary py-4">
                  Depo yok.
                </CTableDataCell>
              </CTableRow>
            )}
            {rows.map(row => (
              <CTableRow key={row.id}>
                <CTableDataCell><span className="tasko-code-link">{row.code}</span></CTableDataCell>
                <CTableDataCell><strong>{row.name}</strong></CTableDataCell>
                <CTableDataCell className="text-end">
                  <div className="d-inline-flex gap-1">
                    <CButton type="button" size="sm" color="primary" variant="ghost" className="tasko-row-btn-primary" onClick={() => edit(row)}>
                      Düzenle
                    </CButton>
                    <CButton type="button" size="sm" color="danger" variant="ghost" onClick={() => remove(row)} aria-label="Sil">
                      <Trash2 size={14} aria-hidden="true" />
                    </CButton>
                  </div>
                </CTableDataCell>
              </CTableRow>
            ))}
          </CTableBody>
        </CTable>
      </CCard>
    </div>
  );
}
