import { type FormEvent, useEffect, useState } from 'react';
import { CButton, CFormCheck, CFormInput, CFormLabel } from '@coreui/react';
import { Pencil, Plus, Star, Truck } from 'lucide-react';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import { errorText } from '../../shared/api/httpClient';
import { ErpFormShell, ErpListView, ErpStatusBadge, type ErpListColumn } from '../../shared/components/coreui';
import { type Carrier, type CarrierInput, createCarrier, listCarriers, updateCarrier } from './api/b2cAdminApi';

const emptyCarrier: CarrierInput = { name: '', trackingUrlTemplate: '', taxNumber: '', isActive: true, isDefault: false };

export function B2CCarriersPage() {
  const { formDisplayMode } = useUiPreferences();
  const [rows, setRows] = useState<Carrier[]>([]);
  const [search, setSearch] = useState('');
  const [editing, setEditing] = useState<Carrier | null>(null);
  const [open, setOpen] = useState(false);
  const [form, setForm] = useState<CarrierInput>(emptyCarrier);
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const load = () => listCarriers().then(setRows).catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
  }, []);

  const patch = (next: Partial<CarrierInput>) => setForm(current => ({ ...current, ...next }));

  const start = (row: Carrier | null) => {
    setEditing(row);
    setForm(row ? { name: row.name, trackingUrlTemplate: row.trackingUrlTemplate ?? '', taxNumber: row.taxNumber ?? '', isActive: row.isActive, isDefault: row.isDefault } : emptyCarrier);
    setFormError('');
    setOpen(true);
  };

  const save = async (event: FormEvent) => {
    event.preventDefault();
    setSaving(true);
    setFormError('');
    setMessage('');
    const body: CarrierInput = { ...form, trackingUrlTemplate: form.trackingUrlTemplate?.trim() || null, taxNumber: form.taxNumber?.trim() || null };
    try {
      if (editing) {
        await updateCarrier(editing.id, body);
      } else {
        await createCarrier(body);
      }
      setMessage(`${form.name} kaydedildi.`);
      setOpen(false);
      await load();
    } catch (reason) {
      setFormError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const makeDefault = async (row: Carrier) => {
    setError('');
    setMessage('');
    try {
      await updateCarrier(row.id, { name: row.name, trackingUrlTemplate: row.trackingUrlTemplate ?? null, taxNumber: row.taxNumber ?? null, isActive: true, isDefault: true });
      setMessage(`${row.name} varsayılan taşıyıcı yapıldı.`);
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const needle = search.trim().toLocaleLowerCase('tr-TR');
  const visibleRows = rows.filter(row => !needle || row.name.toLocaleLowerCase('tr-TR').includes(needle));

  const columns: ErpListColumn<Carrier>[] = [
    { key: 'name', label: 'Taşıyıcı', locked: true, sortValue: row => row.name, render: row => row.name },
    { key: 'taxNumber', label: 'VKN/TCKN', render: row => row.taxNumber || <ErpStatusBadge tone="warning" label="Eksik" /> },
    { key: 'tracking', label: 'Takip Linki', render: row => row.trackingUrlTemplate || '—' },
    { key: 'default', label: 'Varsayılan', render: row => (row.isDefault ? <ErpStatusBadge tone="info" label="Varsayılan" /> : '—') },
    {
      key: 'status',
      label: 'Durum',
      render: row => (row.isActive ? <ErpStatusBadge tone="success" label="Aktif" /> : <ErpStatusBadge tone="secondary" label="Pasif" />),
    },
  ];

  const showList = !open || formDisplayMode === 'drawer';

  return (
    <>
      {showList && (
        <ErpListView
          storageKey="b2cCarriers"
          tableId="b2c-carriers"
          searchId="b2c-carrier-search"
          icon={<Truck size={20} strokeWidth={2.1} />}
          title="Taşıyıcılar"
          subtitle="Vitrin siparişlerini taşıyan kargo firmaları; varsayılan taşıyıcı yeni kargolu siparişe atanır"
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="Taşıyıcı ara..."
          onSearchChange={setSearch}
          headerActions={(
            <CButton id="carrier-new" type="button" size="sm" color="primary" onClick={() => start(null)}>
              <Plus size={14} aria-hidden="true" />
              <span>Yeni Taşıyıcı</span>
            </CButton>
          )}
          columns={columns}
          rows={visibleRows}
          rowKey={row => row.id}
          emptyText="Taşıyıcı yok. Kargolu siparişlere taşıyıcı atanması için en az bir taşıyıcı ekleyin."
          rowActions={row => [
            { key: 'edit', label: 'Değiştir', icon: <Pencil size={14} aria-hidden="true" />, onClick: () => start(row) },
            ...(row.isDefault ? [] : [{ key: 'default', label: 'Varsayılan Yap', icon: <Star size={14} aria-hidden="true" />, onClick: () => makeDefault(row) }]),
          ]}
        />
      )}

      <ErpFormShell
        visible={open}
        icon={<Truck size={18} aria-hidden="true" />}
        breadcrumb={['B2C Vitrin', 'Taşıyıcılar']}
        title={editing ? editing.name : 'Yeni Taşıyıcı'}
        subtitle="Kargo firması ve müşteriye gösterilecek takip linki"
        formId="b2c-carrier"
        saveButtonId="carrier-save"
        saveLabel="Kaydet"
        onClose={() => setOpen(false)}
        onSubmit={save}
        error={formError}
        saving={saving}
        generalTab={(
          <div className="d-flex flex-column gap-3">
            <div>
              <CFormLabel htmlFor="carrier-name">Taşıyıcı adı</CFormLabel>
              <CFormInput id="carrier-name" size="sm" required maxLength={80} value={form.name} onChange={event => patch({ name: event.target.value })} />
            </div>
            <div>
              <CFormLabel htmlFor="carrier-tax-number">VKN / TCKN</CFormLabel>
              <CFormInput
                id="carrier-tax-number"
                size="sm"
                inputMode="numeric"
                maxLength={11}
                pattern="\d{10,11}"
                value={form.taxNumber ?? ''}
                onChange={event => patch({ taxNumber: event.target.value.replace(/\D/g, '') })}
              />
              <small className="text-body-secondary">E-arşiv faturasında taşıyıcı bilgisi olarak gider; boşsa kargolu vitrin siparişi faturalanamaz.</small>
            </div>
            <CFormCheck id="carrier-active" label="Aktif" checked={form.isActive} onChange={event => patch({ isActive: event.target.checked, isDefault: event.target.checked && form.isDefault })} />
            <CFormCheck id="carrier-default" label="Varsayılan taşıyıcı" disabled={!form.isActive} checked={form.isDefault} onChange={event => patch({ isDefault: event.target.checked })} />
          </div>
        )}
        detailTab={(
          <div className="d-flex flex-column gap-3">
            <div>
              <CFormLabel htmlFor="carrier-tracking">Takip linki kalıbı</CFormLabel>
              <CFormInput
                id="carrier-tracking"
                size="sm"
                maxLength={300}
                placeholder="https://kargo.com/takip?no={kod}"
                value={form.trackingUrlTemplate ?? ''}
                onChange={event => patch({ trackingUrlTemplate: event.target.value })}
              />
              <small className="text-body-secondary">{'{kod}'} yerine siparişin kargo takip kodu konur; müşteri sipariş takibinde bu linki görür.</small>
            </div>
          </div>
        )}
      />
    </>
  );
}
