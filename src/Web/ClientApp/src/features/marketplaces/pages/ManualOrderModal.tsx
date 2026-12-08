import { useEffect, useState, type FormEvent } from 'react';
import { BarcodeScannerInput } from '../../../shared/components/BarcodeScannerInput';
import { EntityLookupModal, productLookupColumns } from '../../../shared/components/EntityLookupModal';
import { errorText } from '../../../shared/api/httpClient';
import { createManualOrder, listOrderAvailability } from '../api/marketplaceApi';

type StockRow = { id: number; code: string; name: string; barcode?: string; netQuantity: number };
type Line = { barcode: string; name: string; quantity: string; unitPrice: string; netQuantity: number };

const empty = {
  channel: 'Trendyol',
  orderNumber: '',
  customerName: '',
  phone: '',
  city: '',
  district: '',
  address: '',
  cargoTrackingCode: '',
};

export function ManualOrderModal({ onClose, onCreated }: { onClose: () => void; onCreated: () => void }) {
  const [form, setForm] = useState(empty);
  const [stock, setStock] = useState<StockRow[]>([]);
  const [lines, setLines] = useState<Line[]>([]);
  const [barcode, setBarcode] = useState('');
  const [pickerOpen, setPickerOpen] = useState(false);
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);

  const loadStock = (term = '') => {
    listOrderAvailability(term).then(rows => setStock(rows ?? [])).catch(reason => setError(errorText(reason)));
  };

  useEffect(() => {
    loadStock();
  }, []);

  const addProduct = (row: StockRow, scanned = row.barcode || '') => {
    if (!scanned) return;
    setLines(current => {
      const existing = current.find(line => line.barcode === scanned);
      if (existing) {
        return current.map(line => line.barcode === scanned ? { ...line, quantity: String(Number(line.quantity || 0) + 1) } : line);
      }
      return [...current, { barcode: scanned, name: row.name, quantity: '1', unitPrice: '', netQuantity: Number(row.netQuantity) }];
    });
    setBarcode('');
    setPickerOpen(false);
  };

  const scan = () => {
    const term = barcode.trim();
    const row = stock.find(item => item.barcode === term || item.code === term);
    if (!row) {
      setError('Barkod stok listesinde yok. Yine de satır eklenebilir.');
      setLines(current => [...current, { barcode: term, name: term, quantity: '1', unitPrice: '', netQuantity: 0 }]);
      setBarcode('');
      return;
    }
    setError('');
    addProduct(row, term);
  };

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setSaving(true);
    setError('');
    try {
      await createManualOrder({
        ...form,
        orderNumber: form.orderNumber.trim() || null,
        lines: lines.map(line => ({
          barcode: line.barcode,
          quantity: Number(line.quantity),
          unitPrice: line.unitPrice ? Number(line.unitPrice) : null,
        })),
      });
      onCreated();
      onClose();
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  return (
    <>
      <button type="button" className="drawer-backdrop modal-backdrop" aria-label="Kapat" onClick={onClose} />
      <div className="product-picker" role="dialog" aria-labelledby="manual-order-title">
        <header className="drawer-head">
          <h2 id="manual-order-title">Manuel sipariş</h2>
          <button type="button" className="secondary" onClick={onClose}>Kapat</button>
        </header>
        {error && <p role="alert">{error}</p>}
        <form id="manual-order-form" onSubmit={submit}>
          <label>
            Kanal
            <select id="manual-channel" value={form.channel} onChange={event => setForm({ ...form, channel: event.target.value })}>
              <option value="Trendyol">Trendyol</option>
              <option value="Hepsiburada">Hepsiburada</option>
              <option value="Ciceksepeti">Çiçeksepeti</option>
            </select>
          </label>
          <label>
            Sipariş no
            <input id="manual-order-no" value={form.orderNumber} placeholder="Boşsa MAN-000001" onChange={event => setForm({ ...form, orderNumber: event.target.value })} />
          </label>
          <label>
            Müşteri
            <input id="manual-customer" value={form.customerName} required onChange={event => setForm({ ...form, customerName: event.target.value })} />
          </label>
          <label>
            Telefon
            <input id="manual-phone" value={form.phone} onChange={event => setForm({ ...form, phone: event.target.value })} />
          </label>
          <label>
            İl
            <input id="manual-city" value={form.city} onChange={event => setForm({ ...form, city: event.target.value })} />
          </label>
          <label>
            İlçe
            <input id="manual-district" value={form.district} onChange={event => setForm({ ...form, district: event.target.value })} />
          </label>
          <label>
            Adres
            <input id="manual-address" value={form.address} onChange={event => setForm({ ...form, address: event.target.value })} />
          </label>
          <label>
            Kargo kodu
            <input id="manual-cargo" value={form.cargoTrackingCode} onChange={event => setForm({ ...form, cargoTrackingCode: event.target.value })} />
          </label>
          <BarcodeScannerInput id="manual-barcode" value={barcode} onChange={setBarcode} onScan={scan} onCreated={card => addProduct({ id: card.id, code: card.code, name: card.name, barcode: card.barcode, netQuantity: 0 }, card.barcode)} />
          <button id="manual-picker-open" type="button" className="secondary" onClick={() => { setPickerOpen(true); loadStock(); }}>Ürün seç</button>
          <div className="table-scroll">
            <table id="manual-lines">
              <thead>
                <tr><th>Barkod</th><th>Ürün</th><th>Kalan net stok</th><th>Adet</th><th>Birim fiyat</th></tr>
              </thead>
              <tbody>
                {lines.length === 0 && <tr><td colSpan={5}>Satır yok.</td></tr>}
                {lines.map(line => (
                  <tr key={line.barcode}>
                    <td>{line.barcode}</td>
                    <td>{line.name}</td>
                    <td>{line.netQuantity}</td>
                    <td><input aria-label={`${line.barcode} adet`} type="number" min="0.0001" step="any" value={line.quantity} onChange={event => setLines(current => current.map(item => item.barcode === line.barcode ? { ...item, quantity: event.target.value } : item))} /></td>
                    <td><input aria-label={`${line.barcode} fiyat`} type="number" min="0" step="0.01" value={line.unitPrice} placeholder="Kanal fiyatı" onChange={event => setLines(current => current.map(item => item.barcode === line.barcode ? { ...item, unitPrice: event.target.value } : item))} /></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <button id="manual-order-save" type="submit" disabled={saving || lines.length === 0}>Taslak sipariş oluştur</button>
        </form>
        {pickerOpen && (
          <EntityLookupModal
            title="Stok Kartı Seçiniz"
            dialogId="manual-picker"
            titleId="manual-picker-title"
            searchId="manual-product-search"
            rows={stock.map(row => ({ ...row, onHand: row.netQuantity, storePrice: null }))}
            columns={productLookupColumns}
            rowKey={row => row.id}
            searchText={row => [row.code, row.name, row.barcode].filter(Boolean).join(' ')}
            onClose={() => setPickerOpen(false)}
            onConfirm={row => addProduct(row)}
          />
        )}
      </div>
    </>
  );
}
