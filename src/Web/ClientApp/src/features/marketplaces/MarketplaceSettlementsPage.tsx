import { useEffect, useState } from 'react';
import { CFormLabel, CFormSelect } from '@coreui/react';
import { HandCoins } from 'lucide-react';
import type { SalesChannel } from '../../shared/api/enums';
import { errorText } from '../../shared/api/httpClient';
import {
  ErpListView,
  ErpStatusBadge,
  type ErpActiveFilterChip,
  type ErpListColumn,
} from '../../shared/components/coreui';
import { isString, usePreference } from '../../shared/storage/preferences';
import { money } from '../../shared/utils/formatters';
import {
  type MarketplaceSettlementBalance,
  type MarketplaceSettlementRow,
  getMarketplaceSettlements,
} from './api/marketplaceSettlementApi';

const channelLabels: Partial<Record<SalesChannel, string>> = {
  Trendyol: 'Trendyol',
  Hepsiburada: 'Hepsiburada',
  Ciceksepeti: 'Çiçeksepeti',
};

const isChannel = (value: string): value is SalesChannel => value in channelLabels;

function matches(row: MarketplaceSettlementRow, term: string) {
  if (!term) return true;
  const needle = term.toLocaleLowerCase('tr-TR');
  return [row.orderNumber, row.documentNo, channelLabels[row.channel] ?? row.channel]
    .some(value => value.toLocaleLowerCase('tr-TR').includes(needle));
}

export function MarketplaceSettlementsPage() {
  const [channel, setChannel, resetChannel] = usePreference('filters.marketplaceSettlements.channel', '', isString);
  const [rows, setRows] = useState<MarketplaceSettlementRow[]>([]);
  const [balances, setBalances] = useState<MarketplaceSettlementBalance[]>([]);
  const [search, setSearch] = useState('');
  const [error, setError] = useState('');

  useEffect(() => {
    getMarketplaceSettlements(isChannel(channel) ? channel : undefined)
      .then(result => {
        setRows(result.orders ?? []);
        setBalances(result.balances ?? []);
        setError('');
      })
      .catch(reason => {
        setRows([]);
        setBalances([]);
        setError(errorText(reason));
      });
  }, [channel]);

  const activeFilters: ErpActiveFilterChip[] = isChannel(channel)
    ? [{ key: 'channel', label: `Pazaryeri: ${channelLabels[channel]}`, onRemove: resetChannel }]
    : [];

  const columns: ErpListColumn<MarketplaceSettlementRow>[] = [
    { key: 'date', label: 'Sipariş Tarihi', locked: true, sortValue: row => row.orderDate, render: row => new Date(row.orderDate).toLocaleDateString('tr-TR') },
    { key: 'channel', label: 'Pazaryeri', sortValue: row => row.channel, render: row => channelLabels[row.channel] ?? row.channel },
    { key: 'order', label: 'Sipariş No', sortValue: row => row.orderNumber, render: row => row.orderNumber },
    { key: 'document', label: 'Belge No', render: row => <span className="font-monospace">{row.documentNo}</span> },
    {
      key: 'status',
      label: 'Durum',
      render: row => (row.status === 'Cancelled'
        ? <ErpStatusBadge tone="secondary" label="İptal" />
        : <ErpStatusBadge tone="success" label="Kargolandı" />),
    },
    { key: 'sale', label: 'Satış Tutarı', sortValue: row => row.saleTotal, render: row => <span className="d-block text-end">{money(row.saleTotal)}</span> },
    { key: 'deduction', label: 'Kesinti', sortValue: row => row.deduction, render: row => <span className="d-block text-end text-danger">{money(row.deduction)}</span> },
    { key: 'settlement', label: 'Hakediş', sortValue: row => row.settlement, render: row => <strong className="d-block text-end">{money(row.settlement)}</strong> },
  ];

  return (
    <ErpListView
      storageKey="marketplaceSettlements"
      tableId="settlement-list"
      searchId="settlement-search"
      icon={<HandCoins size={20} strokeWidth={2.1} />}
      title="Pazaryeri Hakedişleri"
      subtitle="Kargolanan siparişlerde satış, pazaryeri kesintisi (komisyon, kargo, hizmet bedeli, stopaj) ve beklenen hakediş. Tahsilatı Finans Fişleri'nden Gelen Havale ile girin."
      error={error}
      searchValue={search}
      searchPlaceholder="Sipariş veya belge no ara..."
      onSearchChange={setSearch}
      drawerFilters={(
        <div>
          <CFormLabel htmlFor="settlement-channel">Pazaryeri</CFormLabel>
          <CFormSelect id="settlement-channel" size="sm" value={channel} onChange={event => setChannel(event.target.value)}>
            <option value="">Tümü</option>
            {Object.entries(channelLabels).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
          </CFormSelect>
        </div>
      )}
      activeFilters={activeFilters}
      onResetFilters={resetChannel}
      columns={columns}
      rows={rows.filter(row => matches(row, search.trim()))}
      rowKey={row => row.id}
      emptyText="Kargolanmış pazaryeri siparişi yok."
      summary={shown => (
        <div className="d-flex flex-wrap gap-4 justify-content-between w-100" id="settlement-summary">
          <span>
            Listelenen: satış <strong>{money(shown.reduce((sum, row) => sum + row.saleTotal, 0))}</strong>
            {' · '}kesinti <strong>{money(shown.reduce((sum, row) => sum + row.deduction, 0))}</strong>
            {' · '}hakediş <strong>{money(shown.reduce((sum, row) => sum + row.settlement, 0))}</strong>
          </span>
          <span className="d-flex flex-wrap gap-3">
            {balances.map(balance => (
              <span key={balance.channel}>
                {balance.name} açık hakediş: <strong>{money(balance.openBalance)} TL</strong>
              </span>
            ))}
          </span>
        </div>
      )}
    />
  );
}
