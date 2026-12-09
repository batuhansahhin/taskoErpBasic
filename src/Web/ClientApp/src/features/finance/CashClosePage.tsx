import { useEffect, useState, type FormEvent } from 'react';
import {
  CAlert,
  CButton,
  CCard,
  CCardBody,
  CCardFooter,
  CCol,
  CFormInput,
  CFormLabel,
  CRow,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { History, Printer, Wallet } from 'lucide-react';
import { errorText } from '../../shared/api/httpClient';
import { ErpPageHeader, ErpQuickModal, ErpStatusBadge } from '../../shared/components/coreui';
import { type CashClose, closeCashDay, getCashClose, listCashCloseHistory } from './api/financeApi';

function today() {
  return new Date().toISOString().slice(0, 10);
}

function daysAgo(days: number) {
  const date = new Date();
  date.setDate(date.getDate() - days);
  return date.toISOString().slice(0, 10);
}

function money(value: unknown) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

function Kpi({ id, label, value }: { id: string; label: string; value: unknown }) {
  return (
    <CCol md={4}>
      <CCard className="tasko-cui-card h-100">
        <CCardBody>
          <small className="text-body-secondary d-block">{label}</small>
          <strong id={id} className="fs-5">{money(value)} TL</strong>
        </CCardBody>
      </CCard>
    </CCol>
  );
}

export function CashClosePage() {
  const [date, setDate] = useState(today);
  const [sheet, setSheet] = useState<CashClose | null>(null);
  const [counted, setCounted] = useState('');
  const [historyOpen, setHistoryOpen] = useState(false);
  const [history, setHistory] = useState<CashClose[]>([]);
  const [historyFrom, setHistoryFrom] = useState(daysAgo(30));
  const [historyTo, setHistoryTo] = useState(today);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);

  const load = (nextDate: string) => {
    setError('');
    getCashClose(nextDate)
      .then(row => {
        setSheet(row);
        setCounted(row.countedCash == null ? '' : String(row.countedCash));
      })
      .catch(reason => setError(errorText(reason)));
  };

  const loadHistory = () => {
    listCashCloseHistory(historyFrom, historyTo)
      .then(rows => setHistory(rows ?? []))
      .catch(reason => setError(errorText(reason)));
  };

  useEffect(() => {
    load(date);
  }, [date]);

  useEffect(() => {
    if (historyOpen) loadHistory();
  }, [historyOpen, historyFrom, historyTo]);

  const expected = Number(sheet?.expectedCash || 0);
  const countedValue = counted === '' ? null : Number(counted);
  const difference = countedValue == null || Number.isNaN(countedValue) ? null : countedValue - expected;

  const save = async (event: FormEvent) => {
    event.preventDefault();
    setSaving(true);
    setError('');
    setMessage('');
    try {
      const saved = await closeCashDay({ businessDate: date, countedCash: Number(counted) });
      setSheet(saved);
      setMessage(saved.difference === 0 ? 'Kasa denk.' : `Fark ${money(saved.difference)} TL olarak kapatıldı.`);
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="d-flex flex-column gap-3">
      <div className="no-print">
        <ErpPageHeader
          icon={<Wallet size={20} strokeWidth={2.1} />}
          title="Günü Kapat"
          subtitle="Günlük nakit tahsilat, beklenen kasa ve sayım farkı"
          actions={(
            <>
              <CButton id="cash-close-history-open" type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => setHistoryOpen(true)}>
                <History size={14} aria-hidden="true" />
                <span>Kapanış Geçmişi</span>
              </CButton>
              <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={() => window.print()}>
                <Printer size={14} aria-hidden="true" />
                <span>Yazdır</span>
              </CButton>
            </>
          )}
        />
      </div>

      {error && <CAlert color="danger" className="mb-0 no-print">{error}</CAlert>}
      {message && <CAlert id="cash-close-message" color="success" className="mb-0 no-print">{message}</CAlert>}

      <div className="print-only">
        <h2>Gün sonu özeti — {date}</h2>
      </div>

      <CRow className="g-3">
        <Kpi id="cash-collection" label="Nakit tahsilat" value={sheet?.collectionCash} />
        <Kpi id="cash-expected" label="Beklenen nakit" value={sheet?.expectedCash} />
        <Kpi id="cash-card" label="Kart / banka" value={sheet?.cardTotal} />
      </CRow>

      <form id="cash-close-form" className="no-print" onSubmit={save}>
        <CCard className="tasko-cui-card">
          <CCardBody>
            <CRow className="g-3 align-items-end">
              <CCol md={4}>
                <CFormLabel htmlFor="cash-close-date">Gün</CFormLabel>
                <CFormInput id="cash-close-date" size="sm" type="date" value={date} onChange={event => setDate(event.target.value)} />
              </CCol>
              <CCol md={4}>
                <CFormLabel htmlFor="cash-counted">Sayılan nakit (TL)</CFormLabel>
                <CFormInput id="cash-counted" size="sm" type="number" min="0" step="0.01" value={counted} onChange={event => setCounted(event.target.value)} required />
              </CCol>
              <CCol md={4} className="d-flex align-items-center gap-2">
                <span id="cash-difference" className={difference != null && difference !== 0 ? 'fw-bold text-danger' : 'fw-bold'}>
                  Fark: {difference == null ? '—' : `${money(difference)} TL`}
                </span>
                {sheet && <ErpStatusBadge tone={sheet.closed ? 'success' : 'warning'} label={sheet.closed ? 'Kapalı' : 'Açık'} />}
              </CCol>
            </CRow>
          </CCardBody>
          <CCardFooter className="bg-transparent d-flex justify-content-end px-4 py-3">
            <CButton id="cash-close-save" type="submit" size="sm" color="primary" disabled={saving}>
              {saving ? 'Kaydediliyor...' : 'Kapanışı Kaydet'}
            </CButton>
          </CCardFooter>
        </CCard>
      </form>

      <div className="print-only">
        <p>Sayılan nakit: {counted === '' ? '—' : `${money(counted)} TL`}</p>
        <p>Fark: {difference == null ? '—' : `${money(difference)} TL`}</p>
        <p>Durum: {sheet?.closed ? 'Kapalı' : 'Açık'}</p>
      </div>

      <ErpQuickModal
        visible={historyOpen}
        size="lg"
        title="Kapanış Geçmişi"
        subtitle="Bir güne tıklayınca o günün kapanışı açılır."
        onClose={() => setHistoryOpen(false)}
        footer={<CButton type="button" size="sm" color="primary" onClick={() => setHistoryOpen(false)}>Kapat</CButton>}
      >
        <div className="d-flex flex-column gap-3">
          <CRow className="g-2">
            <CCol xs={6}>
              <CFormLabel htmlFor="cash-history-from">Başlangıç</CFormLabel>
              <CFormInput id="cash-history-from" size="sm" type="date" value={historyFrom} onChange={event => setHistoryFrom(event.target.value)} />
            </CCol>
            <CCol xs={6}>
              <CFormLabel htmlFor="cash-history-to">Bitiş</CFormLabel>
              <CFormInput id="cash-history-to" size="sm" type="date" value={historyTo} onChange={event => setHistoryTo(event.target.value)} />
            </CCol>
          </CRow>
          <div className="table-responsive" style={{ maxHeight: 380 }}>
            <CTable id="cash-close-history" small hover className="tasko-cui-table mb-0">
              <CTableHead>
                <CTableRow>
                  <CTableHeaderCell>Gün</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Tahsilat</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Beklenen</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Kart</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Sayılan</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Fark</CTableHeaderCell>
                </CTableRow>
              </CTableHead>
              <CTableBody>
                {history.length === 0 && (
                  <CTableRow><CTableDataCell colSpan={6} className="text-body-secondary">Kayıt yok.</CTableDataCell></CTableRow>
                )}
                {history.map(row => (
                  <CTableRow
                    key={row.businessDate}
                    style={{ cursor: 'pointer' }}
                    onClick={() => { setDate(String(row.businessDate).slice(0, 10)); setHistoryOpen(false); }}
                  >
                    <CTableDataCell>{new Date(row.businessDate).toLocaleDateString('tr-TR')}</CTableDataCell>
                    <CTableDataCell className="text-end">{money(row.collectionCash)}</CTableDataCell>
                    <CTableDataCell className="text-end">{money(row.expectedCash)}</CTableDataCell>
                    <CTableDataCell className="text-end">{money(row.cardTotal)}</CTableDataCell>
                    <CTableDataCell className="text-end">{money(row.countedCash)}</CTableDataCell>
                    <CTableDataCell className="text-end"><strong>{money(row.difference)}</strong></CTableDataCell>
                  </CTableRow>
                ))}
              </CTableBody>
            </CTable>
          </div>
        </div>
      </ErpQuickModal>
    </div>
  );
}
