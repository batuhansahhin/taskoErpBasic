import { useEffect, useState } from 'react';
import { CButton, CFormCheck, CFormSelect } from '@coreui/react';
import { PackageCheck, Printer } from 'lucide-react';
import { ErpListView, type ErpListColumn } from '../../shared/components/coreui';
import { oneOf, usePreference } from '../../shared/storage/preferences';
import { code128Bars } from '../../code128';
import { errorText } from '../../shared/api/httpClient';
import { listPackingLabels, type PackingLabel } from './api/marketplaceApi';

const channelLabels: Record<string, string> = {
  Trendyol: 'Trendyol',
  Hepsiburada: 'Hepsiburada',
  Ciceksepeti: 'Çiçeksepeti',
  B2C: 'B2C',
};

function Barcode({ value }: { value: string }) {
  const drawn = code128Bars(value);
  if (!drawn.bars?.length) return null;
  return (
    <svg className="label-barcode" viewBox={`0 0 ${drawn.width} 40`} role="img" aria-label={value}>
      {drawn.bars.map((bar: { x: number; width: number }) => (
        <rect key={`${bar.x}-${bar.width}`} x={bar.x} y="0" width={bar.width} height="40" />
      ))}
    </svg>
  );
}

function hasGift(label: PackingLabel) {
  return Boolean(label.wantGiftPackage || (label.giftNote || '').trim());
}

export function PackingLabelsPage() {
  const [labels, setLabels] = useState<PackingLabel[]>([]);
  const [selected, setSelected] = useState<number[]>([]);
  const [size, setSize] = usePreference<'100' | '80'>('packing.labelSize', '100', oneOf('100', '80'));
  const [search, setSearch] = useState('');
  const [error, setError] = useState('');

  useEffect(() => {
    listPackingLabels()
      .then(rows => {
        const list = rows ?? [];
        setLabels(list);
        setSelected(list.map(item => item.id));
      })
      .catch(reason => setError(errorText(reason)));
  }, []);

  const toggle = (id: number) => {
    setSelected(current => current.includes(id) ? current.filter(item => item !== id) : [...current, id]);
  };

  const print = () => window.print();
  const chosen = labels.filter(item => selected.includes(item.id));
  const giftCount = chosen.filter(hasGift).length;

  const needle = search.trim().toLocaleLowerCase('tr-TR');
  const visible = labels.filter(label => !needle || [label.orderNumber, label.customerName, label.cargoTrackingCode]
    .some(value => (value ?? '').toLocaleLowerCase('tr-TR').includes(needle)));
  const allSelected = visible.length > 0 && visible.every(label => selected.includes(label.id));

  const columns: ErpListColumn<PackingLabel>[] = [
    {
      key: 'select',
      label: '',
      locked: true,
      render: label => (
        <span onClick={event => event.stopPropagation()}>
          <CFormCheck aria-label={`${label.orderNumber} seç`} checked={selected.includes(label.id)} onChange={() => toggle(label.id)} />
        </span>
      ),
    },
    { key: 'order', label: 'Sipariş', locked: true, render: label => <span className="tasko-code-link">{label.orderNumber}</span> },
    { key: 'channel', label: 'Kanal', render: label => channelLabels[label.channel] ?? label.channel },
    {
      key: 'customer',
      label: 'Müşteri',
      render: label => (
        <>
          <strong>{label.customerName}</strong>
          {label.invoiceType === 'Kurumsal' && (
            <div className="small text-body-secondary">{[label.companyTitle, label.taxId && `VKN ${label.taxId}`].filter(Boolean).join(' · ')}</div>
          )}
        </>
      ),
    },
    {
      key: 'gift',
      label: 'Hediye',
      render: label => hasGift(label) ? (
        <span className="badge packing-gift-badge" title={label.giftNote || 'Hediye paketi'}>
          {label.wantGiftPackage ? 'Hediye paketi' : 'Hediye notu'}
          {label.giftNote ? ` — ${label.giftNote}` : ''}
        </span>
      ) : '—',
    },
    {
      key: 'carrier',
      label: 'Taşıyıcı',
      render: label => (label.deliveryMethod === 'StorePickup' ? 'Mağazadan teslim' : label.carrierName || '—'),
    },
    { key: 'cargo', label: 'Kargo', render: label => label.cargoTrackingCode || '—' },
  ];

  return (
    <section>
      <div className="no-print">
        <ErpListView
          storageKey="packingLabels"
          tableId="label-list"
          searchId="label-search"
          icon={<PackageCheck size={20} strokeWidth={2.1} />}
          title="Paketle ve Etiket Bas"
          subtitle="Paketlenecek siparişler için kargo etiketi ve hediye notu kartı"
          error={error}
          searchValue={search}
          searchPlaceholder="Sipariş, müşteri veya kargo kodu ara..."
          onSearchChange={setSearch}
          toolbar={(
            <>
              <CFormSelect id="label-size" size="sm" aria-label="Etiket ölçüsü" style={{ width: 150 }} value={size} onChange={event => setSize(event.target.value === '80' ? '80' : '100')}>
                <option value="100">100 × 100 mm</option>
                <option value="80">80 × 50 mm</option>
              </CFormSelect>
              <CButton
                type="button"
                size="sm"
                color="light"
                className="tasko-btn-outline"
                disabled={visible.length === 0}
                onClick={() => setSelected(allSelected ? [] : visible.map(label => label.id))}
              >
                {allSelected ? 'Seçimi Kaldır' : 'Tümünü Seç'}
              </CButton>
              <CButton id="label-print" type="button" size="sm" color="primary" disabled={chosen.length === 0} onClick={print}>
                <Printer size={14} aria-hidden="true" />
                <span>{giftCount > 0 ? `Etiket + Hediye Kartı (${chosen.length})` : `Etiket Yazdır (${chosen.length})`}</span>
              </CButton>
            </>
          )}
          columns={columns}
          rows={visible}
          rowKey={label => label.id}
            emptyText="Yazdırılacak paket yok."
        />
      </div>
      <div id="packing-labels">
        {chosen.map(label => (
          <div key={label.id} className="packing-print-group">
            <article className={`label-sheet size-${size}`}>
              <strong>{channelLabels[label.channel] ?? label.channel}</strong>
              {(label.carrierName || label.deliveryMethod === 'StorePickup') && (
                <span>{label.deliveryMethod === 'StorePickup' ? 'Mağazadan teslim' : label.carrierName}</span>
              )}
              {hasGift(label) && <span className="packing-gift-badge">Hediye paketi</span>}
              <Barcode value={label.cargoTrackingCode || label.orderNumber} />
              <b>{label.cargoTrackingCode || label.orderNumber}</b>
              <span>{label.customerName}</span>
              {label.invoiceType === 'Kurumsal' && (
                <small>{[label.companyTitle, label.taxId && `VKN ${label.taxId}`].filter(Boolean).join(' · ')}</small>
              )}
              <small>{[label.city, label.district].filter(Boolean).join(' / ') || 'Adres yok'}</small>
              <ul>
                {label.lines.map(line => (
                  <li key={`${label.id}-${line.name}`}>{line.name} × {Number(line.quantity)}</li>
                ))}
              </ul>
              <small>{label.orderNumber}</small>
            </article>
            {hasGift(label) && (
              <article className={`label-sheet gift-note-card size-${size}`} aria-label={`${label.orderNumber} hediye notu kartı`}>
                <p className="gift-note-kicker">Hediye Notu</p>
                <p className="gift-note-body">{(label.giftNote || '').trim() || 'İyi ki varsın.'}</p>
                <small>{label.orderNumber}</small>
              </article>
            )}
          </div>
        ))}
      </div>
    </section>
  );
}
