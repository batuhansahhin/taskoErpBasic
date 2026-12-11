import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  CAlert,
  CBadge,
  CCard,
  CCardBody,
  CCardHeader,
  CCol,
  CRow,
  CSpinner,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import {
  AlertTriangle,
  ArrowRight,
  Clock,
  PackagePlus,
  Plus,
  ShoppingBag,
  Store,
  TrendingUp,
  Wallet,
} from 'lucide-react';
import { panelPath } from '../../app/surfaces';
import { getSetupProgress, type SetupProgress } from '../setup/api/setupApi';
import { useAuth } from '../../components/api-authorization/AuthContext';
import { errorText } from '../../shared/api/httpClient';
import { type OwnerDashboardDto, getOwnerDashboard } from './api/dashboardApi';

function money(value: number | string | null | undefined) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

function qty(value: number | string | null | undefined) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 0, maximumFractionDigits: 2 });
}

function displayNameFromEmail(email?: string) {
  if (!email) return 'Hoş Geldiniz';
  const local = email.split('@')[0] || email;
  return local
    .split(/[._-]+/)
    .filter(Boolean)
    .map(part => part.charAt(0).toUpperCase() + part.slice(1))
    .join(' ');
}

type DonutSlice = {
  label: string;
  value: number;
  color: string;
};

function RevenueDonut({ slices, total }: { slices: DonutSlice[]; total: number }) {
  const radius = 56;
  const circumference = 2 * Math.PI * radius;
  const positive = slices.filter(s => s.value > 0);
  const sum = positive.reduce((acc, s) => acc + s.value, 0);

  let cumulative = 0;

  return (
    <div className="tasko-donut-layout">
      <div className="tasko-donut-wrap" aria-label="Gelir dağılımı grafiği">
        <svg viewBox="0 0 148 148" className="tasko-donut-svg">
          <circle
            cx="74"
            cy="74"
            r={radius}
            fill="none"
            stroke="var(--cui-border-color)"
            strokeWidth="18"
          />
          {sum > 0 &&
            positive.map(slice => {
              const fraction = slice.value / sum;
              const dash = fraction * circumference;
              const offset = -cumulative * circumference;
              cumulative += fraction;
              return (
                <circle
                  key={slice.label}
                  cx="74"
                  cy="74"
                  r={radius}
                  fill="none"
                  stroke={slice.color}
                  strokeWidth="18"
                  strokeDasharray={`${dash} ${circumference - dash}`}
                  strokeDashoffset={offset}
                  transform="rotate(-90 74 74)"
                />
              );
            })}
        </svg>
        <div className="tasko-donut-center">
          <small>Toplam Ciro</small>
          <strong>{money(total)} ₺</strong>
        </div>
      </div>

      <ul className="tasko-donut-legend">
        {slices.map(slice => {
          const pct = sum > 0 ? Math.round((slice.value / sum) * 100) : 0;
          return (
            <li key={slice.label}>
              <span className="legend-left">
                <span className="legend-dot" style={{ background: slice.color }} />
                <span>{slice.label}</span>
              </span>
              <span className="legend-right">
                <strong>{money(slice.value)} ₺</strong>
                <small>%{pct}</small>
              </span>
            </li>
          );
        })}
      </ul>
    </div>
  );
}

export function DashboardPage() {
  const auth = useAuth();
  const email = auth.email;
  const canSeeDashboard = auth.canAccess(['Administrator', 'Finance']);
  const [page, setPage] = useState<OwnerDashboardDto | null>(null);
  const [error, setError] = useState('');
  const [now, setNow] = useState(() => new Date());
  const isAdmin = auth.hasRole('Administrator');
  const [setup, setSetup] = useState<SetupProgress | null>(null);

  useEffect(() => {
    if (!isAdmin) return;
    // Kurulum kartı yardımcıdır: okunamazsa Ana Sayfa yine açılır.
    getSetupProgress().then(setSetup).catch(() => setSetup(null));
  }, [isAdmin]);

  useEffect(() => {
    if (!canSeeDashboard) return;
    getOwnerDashboard()
      .then(setPage)
      .catch(reason => setError(errorText(reason)));
  }, [canSeeDashboard]);

  useEffect(() => {
    const timer = window.setInterval(() => setNow(new Date()), 30000);
    return () => window.clearInterval(timer);
  }, []);

  if (!canSeeDashboard) {
    return (
      <CAlert color="light" className="border">
        Hoş geldiniz{email ? `, ${displayNameFromEmail(email)}` : ''}. Çalışmak istediğiniz ekranı soldaki menüden seçin.
      </CAlert>
    );
  }
  if (error) return <CAlert color="danger">{error}</CAlert>;
  if (!page) {
    return (
      <div className="d-flex align-items-center gap-2 py-4 text-body-secondary">
        <CSpinner size="sm" color="primary" />
        <span>Dashboard verileri yükleniyor...</span>
      </div>
    );
  }

  const b2cRevenue = Number(page.b2CRevenue ?? page.b2cRevenue ?? 0);
  const marketplaceRevenue = Number(page.marketplaceRevenue ?? 0);
  const totalRevenue = marketplaceRevenue + b2cRevenue;
  const userName = displayNameFromEmail(email);

  const timeText = now.toLocaleTimeString('tr-TR', { hour: '2-digit', minute: '2-digit' });
  const dateText = now.toLocaleDateString('tr-TR', {
    day: 'numeric',
    month: 'long',
    year: 'numeric',
    weekday: 'long',
  });

  const donutSlices: DonutSlice[] = [
    { label: 'Pazaryeri Satışları', value: marketplaceRevenue, color: '#0F5C8E' },
    { label: 'B2C Vitrin Satışları', value: b2cRevenue, color: '#2E86DE' },
    { label: 'Kanal Kesintileri', value: Number(page.channelDeductions ?? 0), color: '#94A3B8' },
  ];

  return (
    <div className="d-flex flex-column gap-4">
      {setup && !setup.isComplete && (
        <CAlert color={setup.warnings.length > 0 ? 'warning' : 'info'} className="d-flex flex-wrap align-items-center justify-content-between gap-2 mb-0">
          <span>
            Kurulum: {setup.completedSteps} / {setup.requiredSteps} zorunlu adım tamam.
            {setup.warnings.length > 0 && ` ${setup.warnings.length} adım sıra dışı yapılmış.`}
          </span>
          <Link to={panelPath('/ayarlar/sirket?sekme=kurulum')} className="d-inline-flex align-items-center gap-1">
            <span>Kurulumu Sürdür</span>
            <ArrowRight size={14} aria-hidden="true" />
          </Link>
        </CAlert>
      )}
      <CCard className="tasko-hero border-0">
        <CCardBody className="d-flex flex-column flex-lg-row align-items-lg-center justify-content-between gap-3 p-4">
          <div>
            <h1 className="h4 fw-bold text-white mb-1">Merhaba, {userName}</h1>
            <p className="text-white-75 mb-3 small">
              Bugün toplam <strong className="text-white">{money(totalRevenue)} TL</strong> satış hacmi ve{' '}
              <strong className="text-white">{page.criticalStocks.length}</strong> kritik stok uyarısı bulunuyor.
            </p>
            <div className="d-flex flex-wrap gap-2">
              <Link className="tasko-hero-pill" to={`${panelPath('/stok/kartlar')}?yeni=1`}>
                <Plus size={15} aria-hidden="true" />
                <span>Yeni Ürün</span>
              </Link>
              <Link className="tasko-hero-pill" to={panelPath('/stok/mal-kabul')}>
                <PackagePlus size={15} aria-hidden="true" />
                <span>Mal Girişi</span>
              </Link>
              <Link className="tasko-hero-pill" to={panelPath('/finans/musteriler')}>
                <Wallet size={15} aria-hidden="true" />
                <span>Müşteriler</span>
              </Link>
            </div>
          </div>
          <div className="tasko-hero-clock">
            <div className="hero-time">
              <Clock size={18} aria-hidden="true" />
              <span>{timeText}</span>
            </div>
            <small>{dateText}</small>
          </div>
        </CCardBody>
      </CCard>

      <CRow className="g-3">
        <CCol sm={6} xl={3}>
          <CCard className="tasko-kpi-card tone-1 border-0 h-100" id="kpi-market">
            <CCardBody className="d-flex flex-column justify-content-between">
              <span className="kpi-label">Bugün Pazaryeri</span>
              <strong className="kpi-value">{money(marketplaceRevenue)} TL</strong>
              <small className="kpi-sub">Günlük kanal cirosu</small>
              <ShoppingBag className="kpi-bg-icon" size={56} strokeWidth={1.5} aria-hidden="true" />
            </CCardBody>
          </CCard>
        </CCol>

        <CCol sm={6} xl={3}>
          <CCard className="tasko-kpi-card tone-2 border-0 h-100" id="kpi-b2c">
            <CCardBody className="d-flex flex-column justify-content-between">
              <span className="kpi-label">Bugün B2C Vitrin</span>
              <strong className="kpi-value">{money(b2cRevenue)} TL</strong>
              <small className="kpi-sub">Günlük vitrin cirosu</small>
              <Store className="kpi-bg-icon" size={56} strokeWidth={1.5} aria-hidden="true" />
            </CCardBody>
          </CCard>
        </CCol>

        <CCol sm={6} xl={3}>
          <CCard className="tasko-kpi-card tone-3 border-0 h-100" id="kpi-profit">
            <CCardBody className="d-flex flex-column justify-content-between">
              <span className="kpi-label">Gerçek Net Kâr</span>
              <strong className="kpi-value">{money(page.realNetProfit)} TL</strong>
              <small className="kpi-sub">Kanal kesintisi: {money(page.channelDeductions)} TL</small>
              <TrendingUp className="kpi-bg-icon" size={56} strokeWidth={1.5} aria-hidden="true" />
            </CCardBody>
          </CCard>
        </CCol>

        <CCol sm={6} xl={3}>
          <Link className="tasko-kpi-link" id="kpi-credit" to={panelPath('/raporlar/cari')}>
            <CCard className="tasko-kpi-card tone-4 border-0 h-100">
              <CCardBody className="d-flex flex-column justify-content-between">
                <span className="kpi-label">Toplam Cari Alacak</span>
                <strong className="kpi-value">{money(page.totalCredit)} TL</strong>
                <small className="kpi-sub">{page.topCreditCustomers.length} aktif borçlu cari →</small>
                <Wallet className="kpi-bg-icon" size={56} strokeWidth={1.5} aria-hidden="true" />
              </CCardBody>
            </CCard>
          </Link>
        </CCol>
      </CRow>

      <CRow className="g-3">
        <CCol lg={6}>
          <CCard className="tasko-cui-card h-100">
            <CCardHeader className="d-flex align-items-center justify-content-between bg-transparent">
              <div>
                <h3 className="h6 fw-bold mb-0">Kanal & Kesinti Dağılımı</h3>
                <small className="text-body-secondary">Bugünkü satış kanalları ve kesinti payı</small>
              </div>
            </CCardHeader>
            <CCardBody>
              <RevenueDonut slices={donutSlices} total={totalRevenue} />
            </CCardBody>
          </CCard>
        </CCol>

        <CCol lg={6}>
          <CCard className="tasko-cui-card h-100">
            <CCardHeader className="d-flex align-items-center justify-content-between bg-transparent">
              <div>
                <h3 className="h6 fw-bold mb-0">Kritik Stoklar</h3>
                <small className="text-body-secondary">Minimum stok seviyesinin altındaki ürünler</small>
              </div>
              <CBadge color={page.criticalStocks.length > 0 ? 'danger' : 'success'} shape="rounded-pill">
                {page.criticalStocks.length > 0 ? `${page.criticalStocks.length} uyarı` : 'Sorun yok'}
              </CBadge>
            </CCardHeader>
            <CCardBody className="p-0">
              <CTable hover responsive className="tasko-cui-table mb-0" id="critical-stocks">
                <CTableHead>
                  <CTableRow>
                    <CTableHeaderCell>Ürün</CTableHeaderCell>
                    <CTableHeaderCell>Barkod</CTableHeaderCell>
                    <CTableHeaderCell>Adet</CTableHeaderCell>
                    <CTableHeaderCell>Birim Maliyet</CTableHeaderCell>
                  </CTableRow>
                </CTableHead>
                <CTableBody>
                  {page.criticalStocks.length === 0 && (
                    <CTableRow>
                      <CTableDataCell colSpan={4} className="text-center text-body-secondary py-4">
                        Kritik stok bulunmuyor.
                      </CTableDataCell>
                    </CTableRow>
                  )}
                  {page.criticalStocks.map(row => (
                    <CTableRow key={row.stockCardId}>
                      <CTableDataCell>
                        <Link className="tasko-code-link" to={`${panelPath('/stok/kartlar')}?kart=${row.stockCardId}`}>
                          {row.name}
                        </Link>
                      </CTableDataCell>
                      <CTableDataCell>{row.barcode || '—'}</CTableDataCell>
                      <CTableDataCell>
                        <CBadge color="danger" shape="rounded-pill" className="d-inline-flex align-items-center gap-1">
                          <AlertTriangle size={11} aria-hidden="true" /> {qty(row.quantity)}
                        </CBadge>
                      </CTableDataCell>
                      <CTableDataCell>{money(row.unitCost)} TL</CTableDataCell>
                    </CTableRow>
                  ))}
                </CTableBody>
              </CTable>
            </CCardBody>
          </CCard>
        </CCol>

        <CCol lg={6}>
          <CCard className="tasko-cui-card h-100">
            <CCardHeader className="d-flex align-items-center justify-content-between bg-transparent">
              <div>
                <h3 className="h6 fw-bold mb-0">30 Gündür Satmayanlar</h3>
                <small className="text-body-secondary">Rafta bekleyen stok maliyeti</small>
              </div>
              <Link className="tasko-card-link" to={panelPath('/raporlar/envanter')}>
                Envanter <ArrowRight size={14} aria-hidden="true" />
              </Link>
            </CCardHeader>
            <CCardBody className="p-0">
              <CTable hover responsive className="tasko-cui-table mb-0" id="dead-stocks">
                <CTableHead>
                  <CTableRow>
                    <CTableHeaderCell>Ürün</CTableHeaderCell>
                    <CTableHeaderCell>Barkod</CTableHeaderCell>
                    <CTableHeaderCell>Adet</CTableHeaderCell>
                    <CTableHeaderCell>Rafta Maliyet</CTableHeaderCell>
                  </CTableRow>
                </CTableHead>
                <CTableBody>
                  {page.deadStocks.length === 0 && (
                    <CTableRow>
                      <CTableDataCell colSpan={4} className="text-center text-body-secondary py-4">
                        Ölü stok bulunmuyor.
                      </CTableDataCell>
                    </CTableRow>
                  )}
                  {page.deadStocks.map(row => (
                    <CTableRow key={row.stockCardId}>
                      <CTableDataCell>
                        <Link className="tasko-code-link" to={`${panelPath('/stok/kartlar')}?kart=${row.stockCardId}`}>
                          {row.name}
                        </Link>
                      </CTableDataCell>
                      <CTableDataCell>{row.barcode || '—'}</CTableDataCell>
                      <CTableDataCell>{qty(row.quantity)}</CTableDataCell>
                      <CTableDataCell>{money(row.shelfCost)} TL</CTableDataCell>
                    </CTableRow>
                  ))}
                </CTableBody>
              </CTable>
            </CCardBody>
          </CCard>
        </CCol>

        <CCol lg={6}>
          <CCard className="tasko-cui-card h-100">
            <CCardHeader className="d-flex align-items-center justify-content-between bg-transparent">
              <div>
                <h3 className="h6 fw-bold mb-0">En Yüksek Cari Bakiyeler</h3>
                <small className="text-body-secondary">Tahsilat bekleyen müşteri bakiyeleri</small>
              </div>
              <Link className="tasko-card-link" to={panelPath('/finans/musteriler')}>
                Müşteriler <ArrowRight size={14} aria-hidden="true" />
              </Link>
            </CCardHeader>
            <CCardBody className="p-0">
              <CTable hover responsive className="tasko-cui-table mb-0" id="credit-customers">
                <CTableHead>
                  <CTableRow>
                    <CTableHeaderCell>Müşteri</CTableHeaderCell>
                    <CTableHeaderCell>Telefon</CTableHeaderCell>
                    <CTableHeaderCell>Güncel Borç</CTableHeaderCell>
                  </CTableRow>
                </CTableHead>
                <CTableBody>
                  {page.topCreditCustomers.length === 0 && (
                    <CTableRow>
                      <CTableDataCell colSpan={3} className="text-center text-body-secondary py-4">
                        Cari bakiye bulunmuyor.
                      </CTableDataCell>
                    </CTableRow>
                  )}
                  {page.topCreditCustomers.map(row => (
                    <CTableRow key={row.customerId}>
                      <CTableDataCell>
                        <Link className="tasko-code-link" to={panelPath('/finans/musteriler')}>
                          {row.name}
                        </Link>
                      </CTableDataCell>
                      <CTableDataCell>{row.phone || '—'}</CTableDataCell>
                      <CTableDataCell><strong>{money(row.balance)} TL</strong></CTableDataCell>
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
