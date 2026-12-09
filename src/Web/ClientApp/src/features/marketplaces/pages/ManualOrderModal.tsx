import { useEffect, useState, type FormEvent } from 'react';
import {
  CButton,
  CFormInput,
  CFormLabel,
  CFormSelect,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { ListPlus, Package, ShoppingCart, X } from 'lucide-react';
import { BarcodeScannerInput } from '../../../shared/components/BarcodeScannerInput';
import { EntityLookupModal, productLookupColumns } from '../../../shared/components/EntityLookupModal';
import { ErpFormShell, type ErpFormTab } from '../../../shared/components/coreui';
import { errorText } from '../../../shared/api/httpClient';
import { type OrderAvailability, createManualOrder, listOrderAvailability } from '../api/marketplaceApi';

type StockRow = OrderAvailability;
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

type Field = keyof typeof empty;

export function ManualOrderModal({ onClose, onCreated }: { onClose: () => void; onCreated: () => void }) {
  const [form, setForm] = useState(empty);
  const [stock, setStock] = useState<StockRow[]>([]);
  const [lines, setLines] = useState<Line[]>([]);
  const [barcode, setBarcode] = useState('');
  const [pickerOpen, setPickerOpen] = useState(false);
  const [tab, setTab] = useState('general');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);

  const loadStock = (term = '') => {
    listOrderAvailability(term).then(rows => setStock(rows ?? [])).catch(reason => setError(errorText(reason)));
  };

  useEffect(() => {
    loadStock();
  }, []);

  const set = (field: Field, value: string) => setForm(current => ({ ...current, [field]: value }));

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
    if (!term) return;
    const row = stock.find(item => item.barcode === term || item.code === term);
    if (!row) {
      setError('Barkod stok listesinde yok. Yine de satır eklendi.');
      setLines(current => [...current, { barcode: term, name: term, quantity: '1', unitPrice: '', netQuantity: 0 }]);
      setBarcode('');
      return;
    }
    setError('');
    addProduct(row, term);
  };

  const updateLine = (target: string, patch: Partial<Line>) =>
    setLines(current => current.map(item => item.barcode === target ? { ...item, ...patch } : item));

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (lines.length === 0) {
      setTab('lines');
      setError('En az bir ürün satırı ekleyin.');
      return;
    }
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

  const text = (field: Field, label: string, options: { required?: boolean; placeholder?: string; col?: string } = {}) => (
    <div className={options.col ?? 'col-sm-6'}>
      <CFormLabel htmlFor={`manual-${field}`}>{label}</CFormLabel>
      <CFormInput
        id={`manual-${field}`}
        size="sm"
        value={form[field]}
        required={options.required}
        placeholder={options.placeholder}
        onChange={event => set(field, event.target.value)}
      />
    </div>
  );

  const generalTab = (
    <div className="row g-3">
      <div className="col-sm-6">
        <CFormLabel htmlFor="manual-channel">Kanal</CFormLabel>
        <CFormSelect id="manual-channel" size="sm" value={form.channel} onChange={event => set('channel', event.target.value)}>
          <option value="Trendyol">Trendyol</option>
          <option value="Hepsiburada">Hepsiburada</option>
          <option value="Ciceksepeti">Çiçeksepeti</option>
        </CFormSelect>
      </div>
      {text('orderNumber', 'Sipariş no', { placeholder: 'Boşsa MAN-000001' })}
      {text('customerName', 'Müşteri', { required: true })}
      {text('phone', 'Telefon')}
      {text('cargoTrackingCode', 'Kargo kodu')}
    </div>
  );

  const detailTab = (
    <div className="row g-3">
      {text('city', 'İl')}
      {text('district', 'İlçe')}
      {text('address', 'Adres', { col: 'col-12' })}
    </div>
  );

  const linesTab = (
    <div className="d-flex flex-column gap-3">
      <div className="d-flex flex-wrap align-items-end gap-2">
        <div className="flex-grow-1">
          <BarcodeScannerInput
            id="manual-barcode"
            value={barcode}
            onChange={setBarcode}
            onScan={scan}
            onCreated={card => addProduct({ id: card.id, code: card.code, name: card.name, barcode: card.barcode, netQuantity: 0 }, card.barcode)}
          />
        </div>
        <CButton id="manual-picker-open" type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => { setPickerOpen(true); loadStock(); }}>
          <ListPlus size={14} aria-hidden="true" />
          <span>Ürün Seç</span>
        </CButton>
      </div>
      <div className="table-responsive">
        <CTable id="manual-lines" small hover className="tasko-cui-table mb-0">
          <CTableHead>
            <CTableRow>
              <CTableHeaderCell>Barkod</CTableHeaderCell>
              <CTableHeaderCell>Ürün</CTableHeaderCell>
              <CTableHeaderCell className="text-end">Kalan Net Stok</CTableHeaderCell>
              <CTableHeaderCell style={{ width: 110 }}>Adet</CTableHeaderCell>
              <CTableHeaderCell style={{ width: 140 }}>Birim Fiyat</CTableHeaderCell>
              <CTableHeaderCell style={{ width: 40 }} />
            </CTableRow>
          </CTableHead>
          <CTableBody>
            {lines.length === 0 && (
              <CTableRow><CTableDataCell colSpan={6} className="text-body-secondary">Satır yok. Barkod okutun veya ürün seçin.</CTableDataCell></CTableRow>
            )}
            {lines.map(line => (
              <CTableRow key={line.barcode}>
                <CTableDataCell className="font-monospace">{line.barcode}</CTableDataCell>
                <CTableDataCell>{line.name}</CTableDataCell>
                <CTableDataCell className="text-end">{line.netQuantity}</CTableDataCell>
                <CTableDataCell>
                  <CFormInput
                    size="sm"
                    aria-label={`${line.barcode} adet`}
                    type="number"
                    min="0.0001"
                    step="any"
                    value={line.quantity}
                    onChange={event => updateLine(line.barcode, { quantity: event.target.value })}
                  />
                </CTableDataCell>
                <CTableDataCell>
                  <CFormInput
                    size="sm"
                    aria-label={`${line.barcode} fiyat`}
                    type="number"
                    min="0"
                    step="0.01"
                    placeholder="Kanal fiyatı"
                    value={line.unitPrice}
                    onChange={event => updateLine(line.barcode, { unitPrice: event.target.value })}
                  />
                </CTableDataCell>
                <CTableDataCell>
                  <CButton
                    type="button"
                    size="sm"
                    color="link"
                    className="text-body-secondary p-0"
                    aria-label={`${line.barcode} satırını çıkar`}
                    onClick={() => setLines(current => current.filter(item => item.barcode !== line.barcode))}
                  >
                    <X size={14} aria-hidden="true" />
                  </CButton>
                </CTableDataCell>
              </CTableRow>
            ))}
          </CTableBody>
        </CTable>
      </div>
    </div>
  );

  const tabs: ErpFormTab[] = [
    { key: 'general', label: 'Genel Bilgiler', content: generalTab },
    { key: 'detail', label: 'Detay Bilgiler', content: detailTab },
    { key: 'lines', label: `Ürünler${lines.length ? ` (${lines.length})` : ''}`, icon: <Package size={15} aria-hidden="true" />, content: linesTab },
  ];

  return (
    <>
      <ErpFormShell
        visible
        icon={<ShoppingCart size={18} aria-hidden="true" />}
        breadcrumb={['Sipariş & Sevkiyat', 'Gelen Siparişler']}
        title="Yeni Sipariş"
        subtitle="Telefon, WhatsApp veya panel dışı siparişi taslak olarak havuza alın."
        tabs={tabs}
        activeTab={tab}
        onTabChange={setTab}
        formId="manual-order-form"
        saveButtonId="manual-order-save"
        saveLabel="Taslak Sipariş Oluştur"
        onClose={onClose}
        onSubmit={submit}
        error={error}
        saving={saving}
      />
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
    </>
  );
}
