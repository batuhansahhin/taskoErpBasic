import { useEffect, useState } from 'react';
import { CFormInput, CFormLabel, CFormSelect } from '@coreui/react';
import { ListOrdered } from 'lucide-react';
import { useNavigate } from 'react-router-dom';
import { panelPath } from '../../app/surfaces';
import { errorText } from '../../shared/api/httpClient';
import type { PaymentMethod } from '../../shared/api/enums';
import { type ErpActiveFilterChip, type ErpListColumn, ErpListView } from '../../shared/components/coreui';
import { money } from '../../shared/utils/formatters';
import { listPartyTransactions, type PartyTransaction, type PartyTransactionParty } from './api/financeApi';

const partyLabels: Record<PartyTransactionParty, string> = { Customer: 'Müşteri', Supplier: 'Tedarikçi' };
const methodLabels: Record<PaymentMethod, string> = { Cash: 'Nakit', Card: 'Kredi kartı', Credit: 'Veresiye', Transfer: 'Havale / EFT' };
const categories = ['Satış', 'Tahsilat', 'İade', 'Alım', 'Ödeme', 'Cari Devir'];

function isoDate(date: Date) {
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
}

function defaultRange() {
  const today = new Date();
  return { dateFrom: `${today.getFullYear()}-01-01`, dateTo: isoDate(today) };
}

function displayDate(value: string) {
  const [year, month, day] = value.split('-');
  return `${day}.${month}.${year}`;
}

function matches(row: PartyTransaction, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.partyCode, row.partyName, row.documentNo ?? '', row.note ?? '', row.category]
    .some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

/** Cari Hareket Listesi: müşteri ve tedarikçi defterleri tek listede, salt okunur. */
export function PartyTransactionsPage() {
  const navigate = useNavigate();
  const [range, setRange] = useState(defaultRange);
  const [party, setParty] = useState<PartyTransactionParty | ''>('');
  const [rows, setRows] = useState<PartyTransaction[]>([]);
  const [search, setSearch] = useState('');
  const [error, setError] = useState('');

  useEffect(() => {
    if (!range.dateFrom || !range.dateTo) return;
    let cancelled = false;
    setError('');
    listPartyTransactions({ ...range, party: party || undefined })
      .then(list => { if (!cancelled) setRows(list); })
      .catch(reason => { if (!cancelled) { setRows([]); setError(errorText(reason)); } });
    return () => { cancelled = true; };
  }, [range.dateFrom, range.dateTo, party]);

  const defaults = defaultRange();
  const rangeChanged = range.dateFrom !== defaults.dateFrom || range.dateTo !== defaults.dateTo;
  const activeFilters: ErpActiveFilterChip[] = [
    ...(rangeChanged
      ? [{ key: 'range', label: `Tarih: ${displayDate(range.dateFrom)} – ${displayDate(range.dateTo)}`, onRemove: () => setRange(defaultRange()) }]
      : []),
    ...(party ? [{ key: 'party', label: `Cari türü: ${partyLabels[party]}`, onRemove: () => setParty('') }] : []),
  ];

  const columns: ErpListColumn<PartyTransaction>[] = [
    {
      key: 'date',
      label: 'Tarih',
      locked: true,
      render: row => displayDate(row.transactionDate),
      sortValue: row => row.transactionDate,
      filter: { type: 'text', value: row => displayDate(row.transactionDate) },
    },
    {
      key: 'party',
      label: 'Cari Türü',
      render: row => partyLabels[row.party],
      sortValue: row => row.party,
      filter: { type: 'select', options: [{ value: 'Customer', label: 'Müşteri' }, { value: 'Supplier', label: 'Tedarikçi' }], value: row => row.party },
    },
    {
      key: 'partyCode',
      label: 'Cari Kodu',
      render: row => <span className="tasko-code-link">{row.partyCode}</span>,
      sortValue: row => row.partyCode,
      filter: { type: 'text', value: row => row.partyCode },
      exportValue: row => row.partyCode,
    },
    {
      key: 'partyName',
      label: 'Cari Adı',
      locked: true,
      render: row => <strong>{row.partyName}</strong>,
      sortValue: row => row.partyName,
      filter: { type: 'text', value: row => row.partyName },
      exportValue: row => row.partyName,
    },
    {
      key: 'category',
      label: 'Hareket Türü',
      render: row => row.category,
      sortValue: row => row.category,
      filter: { type: 'select', options: categories.map(category => ({ value: category, label: category })), value: row => row.category },
    },
    {
      key: 'documentNo',
      label: 'Belge No',
      render: row => row.documentNo || '—',
      sortValue: row => row.documentNo,
      filter: { type: 'text', value: row => row.documentNo },
      exportValue: row => row.documentNo ?? '',
    },
    {
      key: 'paymentMethod',
      label: 'Ödeme Şekli',
      render: row => (row.paymentMethod ? methodLabels[row.paymentMethod] : '—'),
      sortValue: row => (row.paymentMethod ? methodLabels[row.paymentMethod] : ''),
      filter: {
        type: 'select',
        options: (Object.keys(methodLabels) as PaymentMethod[]).map(method => ({ value: method, label: methodLabels[method] })),
        value: row => row.paymentMethod ?? '',
      },
      exportValue: row => (row.paymentMethod ? methodLabels[row.paymentMethod] : ''),
    },
    {
      key: 'debit',
      label: 'Borç',
      align: 'end',
      render: row => (row.debit > 0 ? `${money(row.debit)} TL` : '—'),
      sortValue: row => row.debit,
      exportValue: row => row.debit,
    },
    {
      key: 'credit',
      label: 'Alacak',
      align: 'end',
      render: row => (row.credit > 0 ? `${money(row.credit)} TL` : '—'),
      sortValue: row => row.credit,
      exportValue: row => row.credit,
    },
    {
      key: 'note',
      label: 'Açıklama',
      render: row => row.note || '—',
      sortValue: row => row.note,
      filter: { type: 'text', value: row => row.note },
      exportValue: row => row.note ?? '',
    },
  ];

  const openCard = (row: PartyTransaction) => {
    const path = row.party === 'Customer' ? '/finans/musteriler' : '/finans/tedarikciler';
    navigate(`${panelPath(path)}?kart=${row.partyId}`);
  };

  return (
    <ErpListView
      storageKey="party-transactions"
      tableId="party-transaction-list"
      searchId="party-transaction-search"
      icon={<ListOrdered size={20} aria-hidden="true" />}
      title="Cari Hareket Listesi"
      subtitle="Müşteri ve tedarikçi hareketleri tek listede; Borç/Alacak yönüyle"
      error={error}
      searchValue={search}
      searchPlaceholder="Cari kodu, adı, belge no ya da açıklama ara..."
      onSearchChange={setSearch}
      exportFileName="cari-hareket-listesi"
      drawerFilters={(
        <div className="d-flex flex-column gap-3">
          <div>
            <CFormLabel htmlFor="party-transaction-from">Başlangıç tarihi</CFormLabel>
            <CFormInput
              id="party-transaction-from"
              size="sm"
              type="date"
              value={range.dateFrom}
              onChange={event => setRange(current => ({ ...current, dateFrom: event.target.value }))}
            />
          </div>
          <div>
            <CFormLabel htmlFor="party-transaction-to">Bitiş tarihi</CFormLabel>
            <CFormInput
              id="party-transaction-to"
              size="sm"
              type="date"
              value={range.dateTo}
              onChange={event => setRange(current => ({ ...current, dateTo: event.target.value }))}
            />
            <div className="form-text">Tek seferde en fazla 1 yıllık aralık.</div>
          </div>
          <div>
            <CFormLabel htmlFor="party-transaction-party">Cari türü</CFormLabel>
            <CFormSelect
              id="party-transaction-party"
              size="sm"
              value={party}
              onChange={event => setParty(event.target.value === 'Customer' || event.target.value === 'Supplier' ? event.target.value : '')}
            >
              <option value="">Tümü</option>
              <option value="Customer">Müşteri</option>
              <option value="Supplier">Tedarikçi</option>
            </CFormSelect>
          </div>
        </div>
      )}
      activeFilters={activeFilters}
      onResetFilters={() => { setRange(defaultRange()); setParty(''); }}
      columns={columns}
      rows={rows.filter(row => matches(row, search.trim()))}
      rowKey={row => row.key}
      rowActions={row => [{ key: 'open', label: 'Cari Kartı Aç', onClick: () => openCard(row) }]}
      emptyText="Bu aralıkta cari hareket yok."
      pageSize={25}
      summary={shown => {
        const debit = shown.reduce((sum, row) => sum + row.debit, 0);
        const credit = shown.reduce((sum, row) => sum + row.credit, 0);
        const balance = debit - credit;
        return (
          <>
            <span>Borç: <strong id="party-transaction-debit">{money(debit)} TL</strong></span>
            <span>Alacak: <strong id="party-transaction-credit">{money(credit)} TL</strong></span>
            <span>
              Bakiye: <strong id="party-transaction-balance">{money(Math.abs(balance))} TL {balance > 0 ? 'B' : balance < 0 ? 'A' : ''}</strong>
            </span>
          </>
        );
      }}
    />
  );
}
