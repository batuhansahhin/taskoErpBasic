import { type FormEvent, type ReactNode, useMemo, useState } from 'react';
import { CAlert, CBadge, CButton, CFormCheck, CFormInput, CFormLabel, CFormSelect, CFormSwitch } from '@coreui/react';
import { Copy, Eye, KeyRound, Pencil, Plus, Trash2, UserRound, Users } from 'lucide-react';
import { useUiPreferences } from '../../components/UiPreferencesContext';
import { errorText } from '../../shared/api/httpClient';
import { ErpFormShell, ErpListView, ErpQuickModal, type ErpActiveFilterChip, type ErpListColumn } from '../../shared/components/coreui';
import { oneOf, usePreference } from '../../shared/storage/preferences';
import {
  BLOOD_TYPES,
  STAFF_ROLES,
  type StaffInput,
  type StaffMember,
  createStaff,
  deleteStaff,
  setStaffPassword,
  updateStaff,
} from './api/staffApi';
import { formatDate, formatPhone, fullName, initials, roleDescriptions, roleLabels } from './staffFormat';

type StatusFilter = 'active' | 'inactive' | 'all';
const statusLabels: Record<StatusFilter, string> = { active: 'Aktif', inactive: 'Pasif', all: 'Tümü' };

type FormState = StaffInput & { isActive: boolean; endDate: string };

const emptyForm: FormState = {
  firstName: '',
  lastName: '',
  email: '',
  phone: '',
  title: '',
  address: '',
  bloodType: '',
  emergencyContactName: '',
  emergencyContactPhone: '',
  startDate: '',
  roles: [],
  isActive: true,
  endDate: '',
};

function toForm(member: StaffMember): FormState {
  return {
    firstName: member.firstName,
    lastName: member.lastName,
    email: member.email,
    phone: formatPhone(member.phone),
    title: member.title ?? '',
    address: member.address ?? '',
    bloodType: member.bloodType ?? '',
    emergencyContactName: member.emergencyContactName ?? '',
    emergencyContactPhone: formatPhone(member.emergencyContactPhone),
    startDate: member.startDate ?? '',
    roles: member.roles,
    isActive: member.isActive,
    endDate: member.endDate ?? '',
  };
}

const orNull = (value: string | null) => (value && value.trim() ? value.trim() : null);

function RoleBadges({ roles }: { roles: string[] }) {
  if (roles.length === 0) return <span className="text-body-secondary">—</span>;
  return (
    <span className="d-inline-flex flex-wrap gap-1">
      {roles.map(role => <CBadge key={role} color="info" className="bg-opacity-25 text-info-emphasis">{roleLabels[role] ?? role}</CBadge>)}
    </span>
  );
}

function StatusBadge({ active }: { active: boolean }) {
  return <CBadge color={active ? 'success' : 'secondary'} className="bg-opacity-25 text-body">● {active ? 'Aktif' : 'Pasif'}</CBadge>;
}

function InfoCard({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="col-md-4">
      <div className="border rounded p-3 h-100">
        <div className="small text-uppercase fw-semibold text-body-secondary mb-1" style={{ fontSize: '0.7rem' }}>{label}</div>
        <div className="text-break">{children}</div>
      </div>
    </div>
  );
}

export function StaffListTab({ staff, error, reload }: { staff: StaffMember[]; error: string; reload: () => Promise<void> }) {
  const { formDisplayMode } = useUiPreferences();
  const [search, setSearch] = useState('');
  const [status, setStatus, resetStatus] = usePreference<StatusFilter>('filters.staff.status', 'active', oneOf<StatusFilter>('active', 'inactive', 'all'));
  const [message, setMessage] = useState('');
  const [summary, setSummary] = useState<StaffMember | null>(null);
  const [editing, setEditing] = useState<StaffMember | null>(null);
  const [creating, setCreating] = useState(false);
  const [form, setForm] = useState<FormState>(emptyForm);
  const [formError, setFormError] = useState('');
  const [saving, setSaving] = useState(false);
  const [code, setCode] = useState<{ name: string; email: string; value: string } | null>(null);
  const [copied, setCopied] = useState(false);
  const [passwordFor, setPasswordFor] = useState<StaffMember | null>(null);
  const [password, setPassword] = useState('');
  const [passwordAgain, setPasswordAgain] = useState('');
  const [passwordError, setPasswordError] = useState('');
  const [deleting, setDeleting] = useState<StaffMember | null>(null);
  const [deleteError, setDeleteError] = useState('');

  const rows = useMemo(() => {
    const needle = search.trim().toLocaleLowerCase('tr-TR');
    return staff
      .filter(member => status === 'all' || member.isActive === (status === 'active'))
      .filter(member => {
        if (!needle) return true;
        const text = [
          member.profileId, member.firstName, member.lastName, fullName(member), member.email, member.phone, formatPhone(member.phone),
          member.title, member.address, member.bloodType, member.emergencyContactName, member.emergencyContactPhone,
          ...member.roles.map(role => roleLabels[role] ?? role), member.isActive ? 'Aktif' : 'Pasif',
        ].filter(Boolean).join(' ').toLocaleLowerCase('tr-TR');
        return text.includes(needle);
      });
  }, [staff, search, status]);

  const set = <K extends keyof FormState>(key: K, value: FormState[K]) => setForm(current => ({ ...current, [key]: value }));

  const openNew = () => {
    setEditing(null);
    setCreating(true);
    setForm({ ...emptyForm, roles: ['StockClerk'] });
    setFormError('');
  };

  const openEdit = (member: StaffMember) => {
    setSummary(null);
    setCreating(false);
    setEditing(member);
    setForm(toForm(member));
    setFormError('');
  };

  const closeForm = () => {
    setCreating(false);
    setEditing(null);
  };

  const toggleRole = (role: string) =>
    set('roles', form.roles.includes(role) ? form.roles.filter(item => item !== role) : [...form.roles, role]);

  const save = async (event: FormEvent) => {
    event.preventDefault();
    setFormError('');
    if (form.roles.length === 0) {
      setFormError('En az bir rol seçin.');
      return;
    }

    const input: StaffInput = {
      firstName: form.firstName.trim(),
      lastName: form.lastName.trim(),
      email: form.email.trim(),
      phone: orNull(form.phone),
      title: orNull(form.title),
      address: orNull(form.address),
      bloodType: orNull(form.bloodType),
      emergencyContactName: orNull(form.emergencyContactName),
      emergencyContactPhone: orNull(form.emergencyContactPhone),
      startDate: orNull(form.startDate),
      roles: form.roles,
    };
    setSaving(true);
    try {
      if (creating) {
        const created = await createStaff(input);
        setCode({ name: fullName(created.member), email: created.member.email, value: created.temporaryPassword });
        setCopied(false);
        setMessage(`${fullName(created.member)} eklendi.`);
      } else if (editing) {
        const updated = await updateStaff(editing.id, { ...input, isActive: form.isActive, endDate: orNull(form.endDate) });
        setMessage(`${fullName(updated)} güncellendi.`);
      }
      closeForm();
      await reload();
    } catch (reason) {
      setFormError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const openPassword = (member: StaffMember) => {
    setPasswordFor(member);
    setPassword('');
    setPasswordAgain('');
    setPasswordError('');
  };

  const savePassword = async (event: FormEvent) => {
    event.preventDefault();
    if (!passwordFor) return;
    if (password.length < 8) {
      setPasswordError('Şifre en az 8 karakter olmalı.');
      return;
    }
    if (password !== passwordAgain) {
      setPasswordError('Şifreler eşleşmiyor.');
      return;
    }
    setSaving(true);
    try {
      await setStaffPassword(passwordFor.id, password);
      setMessage(`${fullName(passwordFor)} için şifre belirlendi; ilk girişte değiştirmesi istenecek.`);
      setPasswordFor(null);
    } catch (reason) {
      setPasswordError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const confirmDelete = async () => {
    if (!deleting) return;
    setSaving(true);
    setDeleteError('');
    try {
      await deleteStaff(deleting.id);
      setMessage(`${fullName(deleting)} silindi.`);
      setDeleting(null);
      setSummary(null);
      await reload();
    } catch (reason) {
      setDeleteError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const copyCode = async () => {
    if (!code) return;
    try {
      await navigator.clipboard.writeText(code.value);
      setCopied(true);
    } catch {
      setCopied(false);
    }
  };

  const columns: ErpListColumn<StaffMember>[] = [
    { key: 'id', label: 'ID', render: row => row.profileId ?? '—', sortValue: row => row.profileId ?? Number.MAX_SAFE_INTEGER },
    { key: 'firstName', label: 'Ad', locked: true, render: row => row.firstName || '—', sortValue: row => row.firstName.toLocaleLowerCase('tr-TR') },
    { key: 'lastName', label: 'Soyad', render: row => row.lastName || '—', sortValue: row => row.lastName.toLocaleLowerCase('tr-TR') },
    { key: 'email', label: 'E-posta', render: row => row.email, sortValue: row => row.email },
    { key: 'phone', label: 'Telefon', render: row => formatPhone(row.phone) || '—', exportValue: row => formatPhone(row.phone) },
    { key: 'roles', label: 'Rol', render: row => <RoleBadges roles={row.roles} />, exportValue: row => row.roles.map(role => roleLabels[role] ?? role).join(', ') },
    { key: 'status', label: 'Durum', render: row => <StatusBadge active={row.isActive} />, exportValue: row => (row.isActive ? 'Aktif' : 'Pasif'), sortValue: row => row.isActive },
    { key: 'created', label: 'Oluşturulma', render: row => formatDate(row.createdAt) || '—', sortValue: row => row.createdAt ?? '' },
  ];

  const chips: ErpActiveFilterChip[] = status === 'active' ? [] : [{ key: 'status', label: `Durum: ${statusLabels[status]}`, onRemove: resetStatus }];

  // Tam sayfa form modunda form açıkken liste gizlenir (diğer kart ekranlarıyla aynı).
  const showList = (!creating && editing === null) || formDisplayMode === 'drawer';

  return (
    <>
      {showList && (
      <ErpListView
        storageKey="staffMembers"
        tableId="staff-table"
        searchId="staff-search"
        icon={<Users size={20} strokeWidth={2.1} />}
        title="Personeller"
        subtitle={`Toplam ${rows.length} personel · hesaplar, roller ve iletişim bilgileri`}
        error={error}
        message={message}
        searchValue={search}
        searchPlaceholder="Personel ara..."
        onSearchChange={setSearch}
        drawerFilters={(
          <div>
            <CFormLabel htmlFor="staff-status">Durum</CFormLabel>
            <CFormSelect id="staff-status" size="sm" value={status} onChange={event => setStatus(event.target.value as StatusFilter)}>
              {(Object.keys(statusLabels) as StatusFilter[]).map(value => <option key={value} value={value}>{statusLabels[value]}</option>)}
            </CFormSelect>
          </div>
        )}
        activeFilters={chips}
        onResetFilters={resetStatus}
        headerActions={(
          <CButton id="staff-new" type="button" size="sm" color="primary" onClick={openNew}>
            <Plus size={14} aria-hidden="true" /> Personel Ekle
          </CButton>
        )}
        columns={columns}
        rows={rows}
        rowKey={row => row.id}
        emptyText="Personel bulunamadı."
        rowActions={row => [
          { key: 'summary', label: 'Özet', icon: <Eye size={14} aria-hidden="true" />, onClick: () => setSummary(row) },
          { key: 'edit', label: 'Düzenle', icon: <Pencil size={14} aria-hidden="true" />, onClick: () => openEdit(row) },
          ...(row.isSelf ? [] : [
            { key: 'password', label: 'Şifre Belirle', icon: <KeyRound size={14} aria-hidden="true" />, onClick: () => openPassword(row) },
            { key: 'delete', label: 'Sil', icon: <Trash2 size={14} aria-hidden="true" />, danger: true, onClick: () => { setDeleteError(''); setDeleting(row); } },
          ]),
        ]}
      />
      )}

      <ErpQuickModal
        visible={summary !== null}
        size="xl"
        title={summary ? fullName(summary) : ''}
        subtitle={summary?.updatedAt ? `Son güncelleme: ${formatDate(summary.updatedAt)}` : undefined}
        onClose={() => setSummary(null)}
        footer={summary && (
          <>
            <CButton type="button" size="sm" color="primary" variant="outline" onClick={() => openEdit(summary)}>
              <Pencil size={14} aria-hidden="true" /> Düzenle
            </CButton>
            {!summary.isSelf && (
              <CButton type="button" size="sm" color="danger" variant="outline" onClick={() => { setDeleteError(''); setDeleting(summary); }}>
                <Trash2 size={14} aria-hidden="true" /> Sil
              </CButton>
            )}
          </>
        )}
      >
        {summary && (
          <div className="d-flex flex-column gap-3" id="staff-summary">
            <div className="d-flex align-items-center gap-2">
              <span className="rounded bg-body-tertiary fw-semibold d-inline-flex align-items-center justify-content-center" style={{ width: 36, height: 36 }}>{initials(summary)}</span>
              <strong>{fullName(summary)}</strong>
              {summary.profileId && <CBadge color="info" className="bg-opacity-25 text-info-emphasis">ID {summary.profileId}</CBadge>}
              <StatusBadge active={summary.isActive} />
            </div>
            <div className="row g-2">
              <InfoCard label="E-posta">{summary.email}</InfoCard>
              <InfoCard label="Görev">{summary.title || '—'}</InfoCard>
              <InfoCard label="Adres">{summary.address || '—'}</InfoCard>
              <InfoCard label="Kan grubu">{summary.bloodType || '—'}</InfoCard>
              <InfoCard label="Telefon">{formatPhone(summary.phone) || '—'}</InfoCard>
              <InfoCard label="Acil durumda ulaşılacak kişi">
                {summary.emergencyContactName || summary.emergencyContactPhone
                  ? [summary.emergencyContactName, formatPhone(summary.emergencyContactPhone)].filter(Boolean).join(' · ')
                  : '—'}
              </InfoCard>
              <InfoCard label="İşe giriş tarihi">{formatDate(summary.startDate) || '—'}</InfoCard>
              <InfoCard label="İşten çıkış tarihi">{summary.endDate ? formatDate(summary.endDate) : summary.isActive ? 'Devam Ediyor' : '—'}</InfoCard>
              <InfoCard label="Rol"><RoleBadges roles={summary.roles} /></InfoCard>
            </div>
          </div>
        )}
      </ErpQuickModal>

      <ErpFormShell
        visible={creating || editing !== null}
        icon={<UserRound size={18} aria-hidden="true" />}
        breadcrumb={['Ayarlar', 'Personel Yönetimi']}
        title={creating ? 'Personel Ekle' : editing ? fullName(editing) : ''}
        subtitle={creating ? 'Kaydettiğinizde sistem tek kullanımlık bir giriş kodu oluşturur.' : editing?.email}
        formId="staff-form"
        saveButtonId="staff-save"
        saveLabel={creating ? 'Oluştur' : 'Kaydet'}
        saving={saving}
        error={formError}
        onClose={closeForm}
        onSubmit={save}
        generalTab={(
          <div className="row g-3">
            <div className="col-md-6">
              <CFormLabel htmlFor="staff-first-name">Ad *</CFormLabel>
              <CFormInput id="staff-first-name" size="sm" required maxLength={100} placeholder="Ad" value={form.firstName} onChange={event => set('firstName', event.target.value)} />
            </div>
            <div className="col-md-6">
              <CFormLabel htmlFor="staff-last-name">Soyad *</CFormLabel>
              <CFormInput id="staff-last-name" size="sm" required maxLength={100} placeholder="Soyad" value={form.lastName} onChange={event => set('lastName', event.target.value)} />
            </div>
            <div className="col-md-6">
              <CFormLabel htmlFor="staff-email">E-posta *</CFormLabel>
              <CFormInput id="staff-email" type="email" size="sm" required maxLength={256} autoComplete="off" placeholder="ornek@sirket.com" value={form.email} onChange={event => set('email', event.target.value)} />
            </div>
            <div className="col-md-6">
              <CFormLabel htmlFor="staff-phone">Telefon</CFormLabel>
              <CFormInput id="staff-phone" type="tel" size="sm" maxLength={20} placeholder="0(5XX) XXX XX XX" value={form.phone ?? ''} onChange={event => set('phone', event.target.value)} />
            </div>
            <div className="col-md-6">
              <CFormLabel htmlFor="staff-title">Görev / Unvan</CFormLabel>
              <CFormInput id="staff-title" size="sm" maxLength={128} placeholder="Örn: Mağaza Sorumlusu" value={form.title ?? ''} onChange={event => set('title', event.target.value)} />
            </div>
            <div className="col-md-6">
              <CFormLabel htmlFor="staff-start-date">İşe giriş tarihi</CFormLabel>
              <CFormInput id="staff-start-date" type="date" size="sm" value={form.startDate ?? ''} onChange={event => set('startDate', event.target.value)} />
            </div>
            {editing && (
              <>
                <div className="col-md-6">
                  <CFormLabel htmlFor="staff-end-date">İşten çıkış tarihi</CFormLabel>
                  <CFormInput id="staff-end-date" type="date" size="sm" value={form.endDate} onChange={event => set('endDate', event.target.value)} />
                </div>
                <div className="col-md-6 d-flex align-items-end">
                  <CFormSwitch
                    id="staff-active"
                    label={form.isActive ? 'Aktif: panele giriş yapabilir' : 'Pasif: panele giriş yapamaz'}
                    checked={form.isActive}
                    disabled={editing.isSelf}
                    onChange={event => set('isActive', event.target.checked)}
                  />
                </div>
              </>
            )}
            <div className="col-12">
              <CFormLabel className="d-block">Rol *</CFormLabel>
              <div className="row g-2">
                {STAFF_ROLES.map(role => (
                  <div key={role} className="col-md-6">
                    <div className="p-2 px-3 rounded border h-100">
                      <CFormCheck id={`staff-role-${role}`} label={roleLabels[role]} checked={form.roles.includes(role)} onChange={() => toggleRole(role)} />
                      <small className="text-body-secondary d-block ps-4 mt-1">{roleDescriptions[role]}</small>
                    </div>
                  </div>
                ))}
              </div>
              <small className="text-body-secondary">Sayfa görme ve işlem yetkileri bu rollerden gelir.</small>
            </div>
            {creating && (
              <div className="col-12">
                <CAlert color="info" className="mb-0 small">
                  Kaydettiğinizde sistem bu personel için tek kullanımlık bir giriş kodu oluşturur. Personel ilk girişte bu kodu kullanır ve kendi şifresini belirler.
                </CAlert>
              </div>
            )}
          </div>
        )}
        detailTab={(
          <div className="row g-3">
            <div className="col-12">
              <CFormLabel htmlFor="staff-address">Adres</CFormLabel>
              <CFormInput id="staff-address" size="sm" maxLength={512} placeholder="Adres bilgisi" value={form.address ?? ''} onChange={event => set('address', event.target.value)} />
            </div>
            <div className="col-md-6">
              <CFormLabel htmlFor="staff-blood">Kan grubu</CFormLabel>
              <CFormSelect id="staff-blood" size="sm" value={form.bloodType ?? ''} onChange={event => set('bloodType', event.target.value)}>
                <option value="">Seçiniz</option>
                {BLOOD_TYPES.map(value => <option key={value} value={value}>{value}</option>)}
              </CFormSelect>
            </div>
            <div className="col-md-6" />
            <div className="col-md-6">
              <CFormLabel htmlFor="staff-emergency-name">Acil durum kişisi — ad soyad</CFormLabel>
              <CFormInput id="staff-emergency-name" size="sm" maxLength={128} placeholder="Ad Soyad" value={form.emergencyContactName ?? ''} onChange={event => set('emergencyContactName', event.target.value)} />
            </div>
            <div className="col-md-6">
              <CFormLabel htmlFor="staff-emergency-phone">Acil durum kişisi — telefon</CFormLabel>
              <CFormInput id="staff-emergency-phone" type="tel" size="sm" maxLength={20} placeholder="0(5XX) XXX XX XX" value={form.emergencyContactPhone ?? ''} onChange={event => set('emergencyContactPhone', event.target.value)} />
            </div>
          </div>
        )}
      />

      <ErpQuickModal
        visible={code !== null}
        staticBackdrop
        title="Tek Kullanımlık Giriş Kodu"
        subtitle={code ? `${code.name} · ${code.email}` : undefined}
        onClose={() => setCode(null)}
        footer={<CButton type="button" size="sm" color="primary" onClick={() => setCode(null)}>Tamam</CButton>}
      >
        {code && (
          <div className="d-flex flex-column gap-3">
            <div className="d-flex align-items-center gap-2">
              <code id="staff-first-login-code" className="fs-3 px-3 py-2 rounded bg-body-tertiary flex-grow-1 text-center">{code.value}</code>
              <CButton type="button" size="sm" color="secondary" variant="outline" onClick={copyCode}>
                <Copy size={14} aria-hidden="true" /> {copied ? 'Kopyalandı' : 'Kopyala'}
              </CButton>
            </div>
            <small className="text-body-secondary">
              Kodu personele iletin. Personel ilk girişte bu kodu kullanır ve kendi şifresini belirler. Kod bir daha gösterilmez;
              kaybolursa satırdaki <strong>Şifre Belirle</strong> ile yeni şifre verebilirsiniz.
            </small>
          </div>
        )}
      </ErpQuickModal>

      <ErpQuickModal
        visible={passwordFor !== null}
        title="Şifre Belirle"
        subtitle={passwordFor ? `${fullName(passwordFor)} · ${passwordFor.email}` : undefined}
        onClose={() => setPasswordFor(null)}
        footer={(
          <>
            <CButton type="button" size="sm" color="secondary" variant="outline" onClick={() => setPasswordFor(null)}>İptal</CButton>
            <CButton type="submit" form="staff-password-form" size="sm" color="primary" disabled={saving}>{saving ? 'Kaydediliyor...' : 'Kaydet'}</CButton>
          </>
        )}
      >
        <form id="staff-password-form" className="d-flex flex-column gap-3" onSubmit={savePassword}>
          {passwordError && <CAlert color="danger" className="mb-0">{passwordError}</CAlert>}
          <div>
            <CFormLabel htmlFor="staff-new-password">Yeni şifre *</CFormLabel>
            <CFormInput id="staff-new-password" type="password" size="sm" required minLength={8} autoComplete="new-password" value={password} onChange={event => setPassword(event.target.value)} />
          </div>
          <div>
            <CFormLabel htmlFor="staff-new-password-again">Yeni şifre (tekrar) *</CFormLabel>
            <CFormInput id="staff-new-password-again" type="password" size="sm" required minLength={8} autoComplete="new-password" value={passwordAgain} onChange={event => setPasswordAgain(event.target.value)} />
          </div>
          <small className="text-body-secondary">En az 8 karakter; büyük harf, küçük harf, rakam ve sembol içermeli. Personel bir sonraki girişinde şifresini değiştirmek zorunda kalır.</small>
        </form>
      </ErpQuickModal>

      <ErpQuickModal
        visible={deleting !== null}
        title="Personeli Sil"
        subtitle={deleting ? `${fullName(deleting)} · ${deleting.email}` : undefined}
        onClose={() => setDeleting(null)}
        footer={(
          <>
            <CButton type="button" size="sm" color="secondary" variant="outline" onClick={() => setDeleting(null)}>Vazgeç</CButton>
            <CButton id="staff-delete-confirm" type="button" size="sm" color="danger" disabled={saving} onClick={confirmDelete}>Evet, Sil</CButton>
          </>
        )}
      >
        {deleteError && <CAlert color="danger">{deleteError}</CAlert>}
        <p className="mb-0">
          Personelin panele girişi kalıcı olarak kapatılır ve listeden kaldırılır. İşlem geçmişinde ve belgelerde adı görünmeye devam eder.
        </p>
      </ErpQuickModal>
    </>
  );
}
