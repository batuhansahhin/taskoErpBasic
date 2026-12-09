import { useEffect, useState } from 'react';
import { CBadge, CFormLabel, CFormSelect } from '@coreui/react';
import { UserRound } from 'lucide-react';
import { errorText } from '../../shared/api/httpClient';
import { ErpListView, type ErpActiveFilterChip, type ErpListColumn } from '../../shared/components/coreui';
import { oneOf, usePreference } from '../../shared/storage/preferences';
import { getB2CCustomers, type B2CCustomersSummary } from './api/b2cAdminApi';

type CustomerRow = B2CCustomersSummary['customers'][number];
type TypeFilter = 'all' | 'individual' | 'corporate';
const isTypeFilter = oneOf<TypeFilter>('all', 'individual', 'corporate');

function money(value: number) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

function matches(row: CustomerRow, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.fullName, row.email, row.phone ?? ''].some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

export function B2CCustomersPage() {
  const [typeFilter, setTypeFilter, resetTypeFilter] = usePreference<TypeFilter>('filters.b2cCustomers.type', 'all', isTypeFilter);
  const [data, setData] = useState<B2CCustomersSummary | null>(null);
  const [search, setSearch] = useState('');
  const [error, setError] = useState('');

  useEffect(() => {
    getB2CCustomers()
      .then(setData)
      .catch(reason => setError(errorText(reason)));
  }, []);

  const rows = (data?.customers ?? [])
    .filter(row => typeFilter === 'all' || (typeFilter === 'corporate') === row.isCorporate)
    .filter(row => matches(row, search.trim()));

  const activeFilters: ErpActiveFilterChip[] = typeFilter === 'all'
    ? []
    : [{ key: 'type', label: `Tip: ${typeFilter === 'corporate' ? 'Kurumsal' : 'Bireysel'}`, onRemove: resetTypeFilter }];

  const columns: ErpListColumn<CustomerRow>[] = [
    { key: 'name', label: 'Ad', locked: true, render: row => <strong>{row.fullName}</strong> },
    { key: 'email', label: 'E-posta', render: row => row.email },
    { key: 'phone', label: 'Telefon', render: row => row.phone || '—' },
    { key: 'type', label: 'Tip', render: row => (row.isCorporate ? 'Kurumsal' : 'Bireysel') },
    { key: 'created', label: 'Kayıt', render: row => new Date(row.createdAt).toLocaleDateString('tr-TR') },
    { key: 'orders', label: 'Sipariş', align: 'end', render: row => row.orderCount },
    { key: 'total', label: 'Toplam', align: 'end', render: row => `${money(row.orderTotal)} TL` },
  ];

  return (
    <ErpListView
      storageKey="b2cCustomers"
      tableId="b2c-customers"
      searchId="b2c-customer-search"
      icon={<UserRound size={20} strokeWidth={2.1} />}
      title="B2C Müşterileri"
      subtitle="Vitrin üyeleri, sipariş sayısı ve ciro özeti"
      error={error}
      searchValue={search}
      searchPlaceholder="Ad, e-posta veya telefon ara..."
      onSearchChange={setSearch}
      drawerFilters={(
        <div>
          <CFormLabel htmlFor="b2c-customer-type">Müşteri tipi</CFormLabel>
          <CFormSelect id="b2c-customer-type" size="sm" value={typeFilter} onChange={event => setTypeFilter(event.target.value as TypeFilter)}>
            <option value="all">Tümü</option>
            <option value="individual">Bireysel</option>
            <option value="corporate">Kurumsal</option>
          </CFormSelect>
        </div>
      )}
      activeFilters={activeFilters}
      onResetFilters={resetTypeFilter}
      toolbar={data && (
        <div className="d-inline-flex flex-wrap align-items-center gap-2 small">
          <CBadge color="secondary" className="fw-normal">{data.customerCount} müşteri</CBadge>
          <CBadge color="secondary" className="fw-normal">{data.orderCount} sipariş</CBadge>
          <CBadge color="secondary" className="fw-normal">{money(data.orderTotal)} TL ciro</CBadge>
        </div>
      )}
      columns={columns}
      rows={rows}
      rowKey={row => row.id}
      emptyText="Müşteri yok."
    />
  );
}
