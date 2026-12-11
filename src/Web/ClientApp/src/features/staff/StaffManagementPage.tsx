import { useCallback, useEffect, useState } from 'react';
import { errorText } from '../../shared/api/httpClient';
import { ErpTabbedPage } from '../../shared/components/coreui';
import { type StaffMember, listStaff } from './api/staffApi';
import { StaffListTab } from './StaffListTab';
import { StaffRolesTab } from './StaffRolesTab';

/** Personel Yönetimi (yalnız Yönetici): Personeller ve salt-okunur Rol ve Yetkiler. */
export function StaffManagementPage() {
  const [staff, setStaff] = useState<StaffMember[]>([]);
  const [error, setError] = useState('');

  const reload = useCallback(async () => {
    try {
      setStaff(await listStaff());
      setError('');
    } catch (reason) {
      setError(errorText(reason));
    }
  }, []);

  useEffect(() => { void reload(); }, [reload]);

  return (
    <ErpTabbedPage
      label="Personel yönetimi sekmeleri"
      tabs={[
        { id: 'personeller', title: 'Personeller', content: <StaffListTab staff={staff} error={error} reload={reload} /> },
        { id: 'roller', title: 'Rol ve Yetkiler', content: <StaffRolesTab staff={staff} /> },
      ]}
    />
  );
}
