import { useEffect, useState } from 'react';
import {
  CAlert,
  CButton,
  CCard,
  CCardBody,
  CCardFooter,
  CCardHeader,
  CCol,
  CFormInput,
  CFormLabel,
  CFormSelect,
  CRow,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { FlaskConical, Send, XCircle } from 'lucide-react';
import { errorText } from '../../shared/api/httpClient';
import { ErpPageHeader, ErpStatusBadge } from '../../shared/components/coreui';
import {
  type MarketplaceMapping,
  type MockMarketplaceState,
  type MockOrder,
  cancelMockOrder,
  getMockState,
  listMappings,
  simulateMockOrder,
} from './api/marketplaceApi';

type MockChannel = 'Trendyol' | 'Hepsiburada' | 'Ciceksepeti';

type MockCustomer = {
  customerName: string;
  city: string;
  district: string;
};

function isMockChannel(value: string): value is MockChannel {
  return value === 'Trendyol' || value === 'Hepsiburada' || value === 'Ciceksepeti';
}

const channels: [MockChannel, string][] = [
  ['Trendyol', 'Trendyol'],
  ['Hepsiburada', 'Hepsiburada'],
  ['Ciceksepeti', 'Çiçeksepeti'],
];

const defaults: Record<MockChannel, MockCustomer> = {
  Trendyol: { customerName: 'Ayşe Yılmaz', city: 'Kocaeli', district: 'İzmit' },
  Hepsiburada: { customerName: 'Mehmet Kaya', city: 'İstanbul', district: 'Kadıköy' },
  Ciceksepeti: { customerName: 'Zeynep Demir', city: 'Ankara', district: 'Çankaya' },
};

export function MarketplaceMockConsole() {
  const [channel, setChannel] = useState<MockChannel>('Trendyol');
  const [mappings, setMappings] = useState<MarketplaceMapping[]>([]);
  const [productId, setProductId] = useState('');
  const [quantity, setQuantity] = useState('1');
  const [customer, setCustomer] = useState<MockCustomer>(defaults.Trendyol);
  const [state, setState] = useState<MockMarketplaceState>({ orders: [], stock: [] });
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  const load = () => {
    Promise.all([listMappings(), getMockState()])
      .then(([rows, snapshot]) => {
        setMappings(rows ?? []);
        setState(snapshot ?? { orders: [], stock: [] });
        setError('');
      })
      .catch(reason => setError(errorText(reason)));
  };

  useEffect(() => {
    load();
    const timer = setInterval(load, 5000);
    return () => clearInterval(timer);
  }, []);

  const products = mappings.filter(item => item.channel === channel);
  const selected = products.find(item => String(item.id) === productId) ?? products[0];

  const changeChannel = (value: string) => {
    if (!isMockChannel(value)) return;
    setChannel(value);
    setCustomer(defaults[value]);
    setProductId('');
  };

  const send = async () => {
    if (!selected) return;
    setBusy(true);
    setError('');
    setMessage('');
    try {
      const created = await simulateMockOrder({
          channel,
          externalBarcode: selected.externalBarcode,
          quantity: Number(quantity),
          customerName: customer.customerName,
          city: customer.city,
          district: customer.district,
          price: 170.9,
      });
      setMessage(`${created.orderNumber} mock havuza bırakıldı. Sandbox açıkken Şimdi Eşitle ile çekilir.`);
      load();
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setBusy(false);
    }
  };

  const cancel = async (order: MockOrder) => {
    setError('');
    try {
      await cancelMockOrder(order.channel, order.orderNumber);
      setMessage(`${order.orderNumber} iptal edildi. Sonraki eşitlemede stok geri alınır.`);
      load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const customerField = (id: string, label: string, key: keyof MockCustomer) => (
    <CCol md={4}>
      <CFormLabel htmlFor={id}>{label}</CFormLabel>
      <CFormInput id={id} size="sm" value={customer[key]} onChange={event => setCustomer({ ...customer, [key]: event.target.value })} />
    </CCol>
  );

  return (
    <div className="d-flex flex-column gap-3" id="mock-console">
      <ErpPageHeader
        icon={<FlaskConical size={20} strokeWidth={2.1} />}
        title="Deneme Siparişi"
        subtitle="Sandbox işaretli pazaryeri ayarları geliştirme ortamında bu sunucuya gider; canlı anahtar kullanılmaz"
      />
      {error && <CAlert color="danger" className="mb-0">{error}</CAlert>}
      {message && <CAlert id="mock-message" color="success" className="mb-0">{message}</CAlert>}

      <CCard className="tasko-cui-card">
        <CCardBody>
          <CRow className="g-3">
            <CCol md={4}>
              <CFormLabel htmlFor="mock-channel">Kanal</CFormLabel>
              <CFormSelect id="mock-channel" size="sm" value={channel} onChange={event => changeChannel(event.target.value)}>
                {channels.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
              </CFormSelect>
            </CCol>
            <CCol md={6}>
              <CFormLabel htmlFor="mock-product">Eşleşmiş ürün</CFormLabel>
              <CFormSelect id="mock-product" size="sm" value={selected ? String(selected.id) : ''} onChange={event => setProductId(event.target.value)}>
                {products.length === 0 && <option value="">Eşleme yok</option>}
                {products.map(item => (
                  <option key={item.id} value={item.id}>{item.code} · {item.name} · {item.externalBarcode}</option>
                ))}
              </CFormSelect>
            </CCol>
            <CCol md={2}>
              <CFormLabel htmlFor="mock-qty">Adet</CFormLabel>
              <CFormInput id="mock-qty" size="sm" type="number" min="0.0001" step="any" value={quantity} onChange={event => setQuantity(event.target.value)} />
            </CCol>
            {customerField('mock-customer', 'Müşteri', 'customerName')}
            {customerField('mock-city', 'İl', 'city')}
            {customerField('mock-district', 'İlçe', 'district')}
          </CRow>
        </CCardBody>
        <CCardFooter className="bg-transparent d-flex justify-content-end px-4 py-3">
          <CButton id="mock-send" type="button" size="sm" color="primary" disabled={busy || !selected} onClick={send}>
            <Send size={14} aria-hidden="true" />
            <span>Sahte Sipariş Gönder</span>
          </CButton>
        </CCardFooter>
      </CCard>

      <CRow className="g-3">
        <CCol lg={5}>
          <CCard className="tasko-cui-card h-100">
            <CCardHeader className="bg-transparent"><h3 className="h6 fw-bold mb-0">Pazaryerine ulaşan son stok</h3></CCardHeader>
            <CCardBody className="p-0">
              <CTable id="mock-stock" small hover responsive className="tasko-cui-table mb-0">
                <CTableHead>
                  <CTableRow>
                    <CTableHeaderCell>Kanal</CTableHeaderCell>
                    <CTableHeaderCell>Barkod</CTableHeaderCell>
                    <CTableHeaderCell className="text-end">Adet</CTableHeaderCell>
                    <CTableHeaderCell>Zaman</CTableHeaderCell>
                  </CTableRow>
                </CTableHead>
                <CTableBody>
                  {(state.stock ?? []).length === 0 && (
                    <CTableRow><CTableDataCell colSpan={4} className="text-body-secondary">Henüz stok bildirimi yok.</CTableDataCell></CTableRow>
                  )}
                  {(state.stock ?? []).map(row => (
                    <CTableRow key={`${row.channel}-${row.barcode}`}>
                      <CTableDataCell>{row.channel}</CTableDataCell>
                      <CTableDataCell className="font-monospace">{row.barcode}</CTableDataCell>
                      <CTableDataCell className="text-end">{row.quantity}</CTableDataCell>
                      <CTableDataCell className="text-nowrap small">{new Date(row.receivedAt).toLocaleString('tr-TR')}</CTableDataCell>
                    </CTableRow>
                  ))}
                </CTableBody>
              </CTable>
            </CCardBody>
          </CCard>
        </CCol>
        <CCol lg={7}>
          <CCard className="tasko-cui-card h-100">
            <CCardHeader className="bg-transparent"><h3 className="h6 fw-bold mb-0">Mock siparişler</h3></CCardHeader>
            <CCardBody className="p-0">
              <CTable id="mock-orders" small hover responsive className="tasko-cui-table mb-0">
                <CTableHead>
                  <CTableRow>
                    <CTableHeaderCell>Kanal</CTableHeaderCell>
                    <CTableHeaderCell>Sipariş</CTableHeaderCell>
                    <CTableHeaderCell>Müşteri</CTableHeaderCell>
                    <CTableHeaderCell>Barkod</CTableHeaderCell>
                    <CTableHeaderCell className="text-end">Adet</CTableHeaderCell>
                    <CTableHeaderCell>Durum</CTableHeaderCell>
                    <CTableHeaderCell />
                  </CTableRow>
                </CTableHead>
                <CTableBody>
                  {(state.orders ?? []).length === 0 && (
                    <CTableRow><CTableDataCell colSpan={7} className="text-body-secondary">Mock sipariş yok.</CTableDataCell></CTableRow>
                  )}
                  {(state.orders ?? []).map(order => (
                    <CTableRow key={`${order.channel}-${order.orderNumber}`}>
                      <CTableDataCell>{order.channel}</CTableDataCell>
                      <CTableDataCell>{order.orderNumber}</CTableDataCell>
                      <CTableDataCell>{order.customerName}</CTableDataCell>
                      <CTableDataCell className="font-monospace">{order.barcode}</CTableDataCell>
                      <CTableDataCell className="text-end">{order.quantity}</CTableDataCell>
                      <CTableDataCell>
                        <ErpStatusBadge tone={order.status === 'Cancelled' ? 'secondary' : 'info'} label={order.status === 'Cancelled' ? 'İptal' : order.status} />
                      </CTableDataCell>
                      <CTableDataCell className="text-end">
                        {order.status !== 'Cancelled' && (
                          <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => cancel(order)}>
                            <XCircle size={14} aria-hidden="true" />
                            <span>İptal Et</span>
                          </CButton>
                        )}
                      </CTableDataCell>
                    </CTableRow>
                  ))}
                </CTableBody>
              </CTable>
            </CCardBody>
          </CCard>
        </CCol>
      </CRow>
    </div>
  );
}
