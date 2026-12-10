import { type FormEvent, useEffect, useMemo, useState } from 'react';
import { CBadge, CButton, CFormCheck, CFormInput, CFormLabel } from '@coreui/react';
import { KeyRound, Pencil, Plus, ShieldCheck, Users } from 'lucide-react';
import { useAuth } from '../../components/api-authorization/AuthContext';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import {
  ErpFormShell,
  type ErpListColumn,
  ErpListView,
  ErpQuickModal,
  type ErpRowActionItem,
} from '../../shared/components/coreui';
import { errorText } from '../../shared/api/httpClient';
import { createStaff, listStaff, resetStaffPassword, setStaffRoles, type StaffUser } from './api/staffApi';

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

export function StaffUsersPage() {
  const { formDisplayMode } = useUiPreferences();
  const [users, setUsers] = useState<StaffUser[]>([]);
  const [search, setSearch] = useState('');
  const [editing, setEditing] = useState<StaffUser | null>(null);
  const [creating, setCreating] = useState(false);
  const [newEmail, setNewEmail] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const { email: currentEmail } = useAuth();
  const [resetting, setResetting] = useState<StaffUser | null>(null);
  const [resetPassword, setResetPassword] = useState('');
  const [resetError, setResetError] = useState('');
  const [selectedRoles, setSelectedRoles] = useState<string[]>([]);
  const [error, setError] = useState('');
  const [formError, setFormError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState(false);

  const load = () =>
    listStaff()
      .then(setUsers)
      .catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
  }, []);

  const openNew = () => {
    setEditing(null);
    setCreating(true);
    setNewEmail('');
    setNewPassword('');
    setSelectedRoles([]);
    setFormError('');
    setMessage('');
  };

  const close = () => {
    setEditing(null);
    setCreating(false);
  };

  const openEdit = (user: StaffUser) => {
    setCreating(false);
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
    if (!editing && !creating) return;
    setSaving(true);
    setFormError('');
    setMessage('');
    try {
      if (creating) {
        await createStaff({ email: newEmail.trim(), temporaryPassword: newPassword, roles: selectedRoles });
        setMessage(`${newEmail.trim()} eklendi. Geçici parolayı kendisine iletin; ilk girişte değiştirecek.`);
      } else if (editing) {
        await setStaffRoles(editing.id, selectedRoles);
        setMessage('Personel yetkileri güncellendi.');
      }
      await load();
      close();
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

  const openReset = (row: StaffUser) => {
    setResetting(row);
    setResetPassword('');
    setResetError('');
    setMessage('');
  };

  const submitReset = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!resetting) return;
    setSaving(true);
    setResetError('');
    try {
      await resetStaffPassword(resetting.id, resetPassword);
      setMessage(`${resetting.email} parolası sıfırlandı. Geçici parolayı kendisine iletin; ilk girişte değiştirecek.`);
      setResetting(null);
    } catch (reason) {
      setResetError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const rowActions = (row: StaffUser): ErpRowActionItem[] => [
    {
      key: 'edit',
      label: 'Yetkileri Değiştir',
      icon: <Pencil size={14} aria-hidden="true" />,
      onClick: () => openEdit(row),
    },
    // Kendi parolası parola değiştirme ekranından değişir.
    ...(row.email.toLocaleLowerCase('tr-TR') === currentEmail.toLocaleLowerCase('tr-TR')
      ? []
      : [{ key: 'reset', label: 'Parolayı Sıfırla', icon: <KeyRound size={14} aria-hidden="true" />, onClick: () => openReset(row) }]),
  ];

  const formOpen = editing !== null || creating;
  const showList = !formOpen || formDisplayMode === 'drawer';

  return (
    <>
      {showList && (
        <ErpListView<StaffUser>
          storageKey="staffUsers"
          tableId="staff-users"
          searchId="staff-users-search"
          icon={<Users size={20} strokeWidth={2.1} />}
          title="Personel & Yetkiler"
          subtitle="Kullanıcı hesapları ve rol bazlı erişim yetkileri"
          error={error}
          message={message}
          searchValue={search}
          searchPlaceholder="E-posta veya rol ara..."
          onSearchChange={setSearch}
          headerActions={(
            <CButton id="staff-new" type="button" size="sm" color="primary" onClick={openNew}>
              <Plus size={14} aria-hidden="true" />
              <span>Yeni Personel</span>
            </CButton>
          )}
          columns={columns}
          rows={filtered}
          rowKey={row => row.id}
          exportFileName="personel-yetkileri"
          rowActions={rowActions}
          emptyText="Kullanıcı bulunamadı."
        />
      )}

      <ErpFormShell
        visible={formOpen}
        icon={<ShieldCheck size={18} aria-hidden="true" />}
        breadcrumb={['Temel Veriler & Ayarlar', 'Personel & Yetkiler']}
        title={creating ? 'Yeni Personel' : editing?.email ?? 'Personel Yetkileri'}
        subtitle={creating ? 'E-posta, geçici parola ve rolleri girin; personel ilk girişte parolasını değiştirir.' : 'Kullanıcının erişebileceği ERP modül rollerini seçin.'}
        formId="staff-role-form"
        saveButtonId="staff-role-save"
        saving={saving}
        error={formError}
        onClose={close}
        onSubmit={save}
        generalTab={(
          <div className="d-flex flex-column gap-3">
            {creating && (
              <>
                <div>
                  <CFormLabel htmlFor="staff-email">E-posta</CFormLabel>
                  <CFormInput id="staff-email" type="email" size="sm" required maxLength={256} autoComplete="off" value={newEmail} onChange={event => setNewEmail(event.target.value)} />
                </div>
                <div>
                  <CFormLabel htmlFor="staff-temp-password">Geçici parola</CFormLabel>
                  <CFormInput id="staff-temp-password" type="text" size="sm" required minLength={6} autoComplete="off" value={newPassword} onChange={event => setNewPassword(event.target.value)} />
                  <small className="text-body-secondary">En az 6 karakter; büyük harf, küçük harf, rakam ve sembol içermeli.</small>
                </div>
              </>
            )}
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
      <ErpQuickModal
        visible={resetting !== null}
        title="Parolayı Sıfırla"
        subtitle={resetting?.email}
        onClose={() => setResetting(null)}
        footer={(
          <>
            <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setResetting(null)}>Vazgeç</CButton>
            <CButton type="submit" form="staff-reset-form" size="sm" color="primary" disabled={saving}>Sıfırla</CButton>
          </>
        )}
      >
        <form id="staff-reset-form" className="d-flex flex-column gap-3" onSubmit={submitReset}>
          {resetError && <div className="alert alert-danger mb-0 py-2 small" role="alert">{resetError}</div>}
          <div>
            <CFormLabel htmlFor="staff-reset-password">Geçici parola</CFormLabel>
            <CFormInput id="staff-reset-password" type="text" size="sm" required minLength={6} autoComplete="off" value={resetPassword} onChange={event => setResetPassword(event.target.value)} />
            <small className="text-body-secondary">En az 6 karakter; büyük harf, küçük harf, rakam ve sembol içermeli. Personel ilk girişte yeni parolasını belirler; eski parolası çalışmaz.</small>
          </div>
        </form>
      </ErpQuickModal>
    </>
  );
}
