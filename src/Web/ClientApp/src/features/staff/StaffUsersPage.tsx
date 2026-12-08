import { useEffect, useState } from 'react';
import {
  CAlert,
  CButton,
  CCard,
  CFormCheck,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { Users } from 'lucide-react';
import { ErpPageHeader } from '../../shared/components/coreui';
import { errorText, http } from '../../shared/api/httpClient';

const ALL_ROLES = ['Administrator', 'StockClerk', 'Finance', 'B2CManager'] as const;

const roleLabels: Record<string, string> = {
  Administrator: 'Yönetici',
  StockClerk: 'Stok',
  Finance: 'Finans',
  B2CManager: 'B2C',
};

type StaffUser = {
  id: string;
  email: string;
  roles: string[];
};

export function StaffUsersPage() {
  const [users, setUsers] = useState<StaffUser[]>([]);
  const [draft, setDraft] = useState<Record<string, string[]>>({});
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');
  const [saving, setSaving] = useState('');

  const load = () =>
    http<StaffUser[]>('/api/Staff')
      .then(rows => {
        setUsers(rows);
        setDraft(Object.fromEntries(rows.map(row => [row.id, [...row.roles]])));
      })
      .catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
  }, []);

  const toggle = (userId: string, role: string) => {
    setDraft(current => {
      const roles = current[userId] ?? [];
      return {
        ...current,
        [userId]: roles.includes(role) ? roles.filter(item => item !== role) : [...roles, role],
      };
    });
  };

  const save = async (userId: string) => {
    setSaving(userId);
    setError('');
    setMessage('');
    try {
      await http(`/api/Staff/${userId}/roles`, {
        method: 'PUT',
        body: JSON.stringify({ roles: draft[userId] ?? [] }),
      });
      await load();
      setMessage('Personel yetkileri güncellendi.');
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving('');
    }
  };

  return (
    <div className="d-flex flex-column gap-3">
      <ErpPageHeader
        icon={<Users size={20} strokeWidth={2.1} />}
        title="Personel & Yetkiler"
        subtitle="Stok, finans ve satış kanalı menüleri kullanıcı rollerine göre kısıtlanır"
      />

      {error && <CAlert color="danger" className="mb-0">{error}</CAlert>}
      {message && <CAlert color="success" className="mb-0">{message}</CAlert>}

      <CCard className="tasko-cui-card">
        <CTable hover responsive className="tasko-cui-table mb-0" id="staff-users">
          <CTableHead>
            <CTableRow>
              <CTableHeaderCell>E-posta</CTableHeaderCell>
              {ALL_ROLES.map(role => <CTableHeaderCell key={role}>{roleLabels[role]}</CTableHeaderCell>)}
              <CTableHeaderCell className="text-end">İşlem</CTableHeaderCell>
            </CTableRow>
          </CTableHead>
          <CTableBody>
            {users.length === 0 && (
              <CTableRow>
                <CTableDataCell colSpan={ALL_ROLES.length + 2} className="text-center text-body-secondary py-4">
                  Kullanıcı yok.
                </CTableDataCell>
              </CTableRow>
            )}
            {users.map(user => (
              <CTableRow key={user.id}>
                <CTableDataCell><strong>{user.email}</strong></CTableDataCell>
                {ALL_ROLES.map(role => (
                  <CTableDataCell key={role}>
                    <CFormCheck
                      aria-label={`${user.email} ${roleLabels[role]}`}
                      checked={(draft[user.id] ?? []).includes(role)}
                      onChange={() => toggle(user.id, role)}
                    />
                  </CTableDataCell>
                ))}
                <CTableDataCell className="text-end">
                  <CButton type="button" size="sm" color="primary" disabled={saving === user.id} onClick={() => save(user.id)}>
                    Kaydet
                  </CButton>
                </CTableDataCell>
              </CTableRow>
            ))}
          </CTableBody>
        </CTable>
      </CCard>
    </div>
  );
}
