import { type FormEvent, useEffect, useMemo, useState } from 'react';
import { CBadge, CFormCheck } from '@coreui/react';
import { Pencil, ShieldCheck, Users } from 'lucide-react';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import {
  ErpFormShell,
  type ErpListColumn,
  ErpListView,
  type ErpRowActionItem,
} from '../../shared/components/coreui';
import { errorText, http } from '../../shared/api/httpClient';

const ALL_ROLES = ['Administrator', 'StockClerk', 'Finance', 'B2CManager'] as const;

const roleLabels: Record<string, string> = {
  Administrator: 'Yönetici',
  StockClerk: 'Stok',
  Finance: 'Finans',
  B2CManager: 'B2C',
};

const roleDescriptions: Record<string, string> = {
  Administrator: 'Tüm modüller, firma ayarları ve personel yetkilendirmesi',
  StockClerk: 'Stok kartları, depolar, giriş/çıkış fişleri, sayım ve transfer',
  Finance: 'Cari kartlar, tahsilat/ödeme, kasa kapanışı ve e-Arşiv',
  B2CManager: 'B2C vitrin kataloğu, siparişler, kuponlar ve pazaryeri yönetimi',
};

type StaffUser = {
  id: string;
  email: string;
  roles: string[];
};

export function StaffUsersPage() {
  const { formDisplayMode } = useUiPreferences();
  const [users, setUsers] = useState<StaffUser[]>([]);
  const [search, setSearch] = useState('');
  const [editing, setEditing] = useState<StaffUser | null>(null);
  const [selectedRoles, setSelectedRoles] = useState<string[]>([]);
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const load = () =>
    http<StaffUser[]>('/api/Staff')
      .then(setUsers)
      .catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
  }, []);

  const openEdit = (user: StaffUser) => {
    setEditing(user);
    setSelectedRoles([...user.roles]);
    setFormError('');
    setMessage('');
  };

  const toggleRole = (role: string) => {
    setSelectedRoles(current => (current.includes(role) ? current.filter(item => item !== role) : [...current, role]));
  };

  const save = async (event: FormEvent) => {
    event.preventDefault();
    if (!editing) return;
    setSaving(true);
    setFormError('');
    setMessage('');
    try {
      await http(`/api/Staff/${editing.id}/roles`, {
        method: 'PUT',
        body: JSON.stringify({ roles: selectedRoles }),
      });
      await load();
      setEditing(null);
      setMessage('Personel yetkileri güncellendi.');
    } catch (reason) {
      setFormError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const filtered = useMemo(() => {
    const q = search.trim().toLocaleLowerCase('tr-TR');
    if (!q) return users;
    return users.filter(user =>
      user.email.toLocaleLowerCase('tr-TR').includes(q)
      || user.roles.some(role => (roleLabels[role] ?? role).toLocaleLowerCase('tr-TR').includes(q)));
  }, [users, search]);

  const columns: ErpListColumn<StaffUser>[] = [
    {
      key: 'email',
      label: 'E-posta',
      locked: true,
      render: row => <strong>{row.email}</strong>,
      sortValue: row => row.email,
      filter: { type: 'text', value: row => row.email },
    },
    {
      key: 'roles',
      label: 'Yetki Rolleri',
      render: row => (
        <div className="d-flex flex-wrap gap-1">
          {row.roles.length === 0 ? (
            <span className="text-body-secondary small">Rol atanmamış</span>
          ) : (
            row.roles.map(role => (
              <CBadge key={role} color="primary" shape="rounded-pill">
                {roleLabels[role] ?? role}
              </CBadge>
            ))
          )}
        </div>
      ),
      sortValue: row => row.roles.map(r => roleLabels[r] ?? r).join(', '),
      filter: { type: 'text', value: row => row.roles.map(r => roleLabels[r] ?? r).join(', ') },
      exportValue: row => row.roles.map(r => roleLabels[r] ?? r).join(', '),
    },
  ];

  const rowActions = (row: StaffUser): ErpRowActionItem[] => [
    {
      key: 'edit',
      label: 'Yetkileri Değiştir',
      icon: <Pencil size={14} aria-hidden="true" />,
      onClick: () => openEdit(row),
    },
  ];

  const showList = editing === null || formDisplayMode === 'drawer';

  return (
    <>
      {showList && (
        <ErpListView<StaffUser>
          storageKey="staffUsers"
          tableId="staff-users"
          searchId="staff-users-search"
          icon={<Users size={20} strokeWidth={2.1} />}
          title="Personel & Yetkiler"
          subtitle="Stok, finans ve satış kanalı menüleri kullanıcı rollerine göre kısıtlanır"
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="E-posta veya rol ara..."
          onSearchChange={setSearch}
          columns={columns}
          rows={filtered}
          rowKey={row => row.id}
          exportFileName="personel-yetkileri"
          rowActions={rowActions}
          emptyText="Kullanıcı bulunamadı."
        />
      )}

      <ErpFormShell
        visible={editing !== null}
        icon={<ShieldCheck size={18} aria-hidden="true" />}
        breadcrumb={['Sistem & Ayarlar', 'Personel & Yetkiler']}
        title={editing?.email ?? 'Personel Yetkileri'}
        subtitle="Kullanıcının erişebileceği ERP modül rollerini seçin."
        formId="staff-role-form"
        saveButtonId="staff-role-save"
        saving={saving}
        error={formError}
        onClose={() => setEditing(null)}
        onSubmit={save}
        generalTab={(
          <div className="d-flex flex-column gap-3">
            {ALL_ROLES.map(role => (
              <div key={role} className="p-2 px-3 rounded border">
                <CFormCheck
                  id={`staff-role-${role}`}
                  label={roleLabels[role]}
                  checked={selectedRoles.includes(role)}
                  onChange={() => toggleRole(role)}
                />
                <small className="text-body-secondary d-block ps-4 mt-1">
                  {roleDescriptions[role]}
                </small>
              </div>
            ))}
          </div>
        )}
        detailTab={(
          <div className="small text-body-secondary">
            Rol değişiklikleri kaydedildiği anda ilgili kullanıcının yeni oturum ve API yetki kontrollerine yansır.
          </div>
        )}
      />
    </>
  );
}
