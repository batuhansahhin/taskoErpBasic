import { useEffect, useState } from 'react';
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
  const [size, setSize] = useState('100');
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

  return (
    <section>
      <div className="no-print">
        <h2>Paketle ve Etiket Bas</h2>
        {error && <p role="alert">{error}</p>}
        <div className="credential-actions">
          <label>
            Ölçü
            <select id="label-size" value={size} onChange={event => setSize(event.target.value)}>
              <option value="100">100 × 100 mm</option>
              <option value="80">80 × 50 mm</option>
            </select>
          </label>
          <button id="label-print" type="button" disabled={chosen.length === 0} onClick={print}>
            {giftCount > 0 ? 'Etiket ve hediye kartı yazdır' : 'Etiket yazdır'}
          </button>
        </div>
        <div className="table-scroll">
          <table id="label-list">
            <thead>
              <tr>
                <th></th>
                <th>Sipariş</th>
                <th>Kanal</th>
                <th>Müşteri</th>
                <th>Hediye</th>
                <th>Kargo</th>
              </tr>
            </thead>
            <tbody>
              {labels.length === 0 && <tr><td colSpan={6}>Yazdırılacak paket yok.</td></tr>}
              {labels.map(label => (
                <tr key={label.id}>
                  <td><input type="checkbox" aria-label={`${label.orderNumber} seç`} checked={selected.includes(label.id)} onChange={() => toggle(label.id)} /></td>
                  <td>{label.orderNumber}</td>
                  <td>{channelLabels[label.channel] ?? label.channel}</td>
                  <td>{label.customerName}</td>
                  <td>
                    {hasGift(label) ? (
                      <span className="badge packing-gift-badge" title={label.giftNote || 'Hediye paketi'}>
                        {label.wantGiftPackage ? 'Hediye paketi' : 'Hediye notu'}
                        {label.giftNote ? ` — ${label.giftNote}` : ''}
                      </span>
                    ) : '—'}
                    {label.invoiceType === 'Kurumsal' && (
                      <div className="packing-invoice">
                        {[label.companyTitle, label.taxId && `VKN ${label.taxId}`].filter(Boolean).join(' · ')}
                      </div>
                    )}
                  </td>
                  <td>{label.cargoTrackingCode || '—'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
      <div id="packing-labels">
        {chosen.map(label => (
          <div key={label.id} className="packing-print-group">
            <article className={`label-sheet size-${size}`}>
              <strong>{channelLabels[label.channel] ?? label.channel}</strong>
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
