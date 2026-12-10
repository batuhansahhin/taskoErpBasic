import { useEffect, useState } from 'react';
import {
  CAlert,
  CButton,
  CCard,
  CCardBody,
  CFormSelect,
  CSpinner,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableFoot,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { Download } from 'lucide-react';
import type { CustomerLedgerEntryType, PaymentMethod, SupplierLedgerEntryType } from '../../../shared/api/enums';
import { errorText } from '../../../shared/api/httpClient';
import {
  type LedgerItem,
  type PartyResource,
  type PartySummaryReport,
  getPartySummaryReport,
} from '../api/financeApi';

const monthNames = [
  'Ocak', 'Şubat', 'Mart', 'Nisan', 'Mayıs', 'Haziran',
  'Temmuz', 'Ağustos', 'Eylül', 'Ekim', 'Kasım', 'Aralık',
];

const entryLabels: Record<CustomerLedgerEntryType | SupplierLedgerEntryType, string> = {
  CreditSale: 'Veresiye satış',
  Collection: 'Tahsilat',
  ReturnCredit: 'İade',
  OpeningBalance: 'Devir borç',
  PurchasePayable: 'Alım borcu',
  Payment: 'Ödeme',
  FinanceDocument: 'Finans fişi',
};

const methodLabels: Partial<Record<PaymentMethod, string>> = {
  Cash: 'Nakit',
  Card: 'Kart',
  Credit: 'Veresiye',
  Transfer: 'Havale / EFT',
};

function money(value?: number) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

function downloadCsv(fileName: string, headers: string[], rows: string[][]) {
  const escape = (cell: string) => `"${String(cell ?? '').replace(/"/g, '""')}"`;
  const lines = [headers.map(escape).join(';'), ...rows.map(row => row.map(escape).join(';'))];
  const blob = new Blob([`\uFEFF${lines.join('\r\n')}`], { type: 'text/csv;charset=utf-8;' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = `${fileName}.csv`;
  link.click();
  URL.revokeObjectURL(url);
}

type Props = {
  resource: PartyResource;
  partyId: number;
  partyCode: string;
  entries: LedgerItem<CustomerLedgerEntryType | SupplierLedgerEntryType>[];
};

export function PartySummaryReportSection({ resource, partyId, partyCode, entries }: Props) {
  const [year, setYear] = useState<number>(() => new Date().getFullYear());
  const [report, setReport] = useState<PartySummaryReport | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');

  useEffect(() => {
    let active = true;
    setLoading(true);
    setError('');
    getPartySummaryReport(resource, partyId, year)
      .then(data => {
        if (active) setReport(data);
      })
      .catch(reason => {
        if (active) setError(errorText(reason));
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => { active = false; };
  }, [resource, partyId, year, entries.length]);

  const totalDebit = report?.monthlyDebtCredit.reduce((sum, row) => sum + row.debitTotal, 0) ?? 0;
  const totalCredit = report?.monthlyDebtCredit.reduce((sum, row) => sum + row.creditTotal, 0) ?? 0;
  const netBalance = totalDebit - totalCredit;
  const netDirection = netBalance > 0 ? 'B' : netBalance < 0 ? 'A' : '—';

  const exportMonthly = () => {
    if (!report) return;
    downloadCsv(
      `${partyCode}-borc-alacak-ozet-${report.year}`,
      ['Ay', 'Borç Toplam (TL)', 'Alacak Toplam (TL)', 'Bakiye (TL)', 'B/A'],
      [
        ...report.monthlyDebtCredit.map(row => [
          monthNames[row.month - 1] ?? String(row.month),
          money(row.debitTotal),
          money(row.creditTotal),
          money(row.balance),
          row.direction,
        ]),
        ['Toplam', money(totalDebit), money(totalCredit), money(Math.abs(netBalance)), netDirection],
      ],
    );
  };

  const exportMovementStatus = () => {
    if (!report) return;
    downloadCsv(
      `${partyCode}-hareket-durum-ozet-${report.year}`,
      ['Hareket Türü', 'Borç (TL)', 'Alacak (TL)', '%', 'Toplam (TL)', 'Bakiye (TL)'],
      report.movementStatuses.map(row => [
        row.category,
        money(row.debit),
        money(row.credit),
        `%${row.percentage.toLocaleString('tr-TR', { maximumFractionDigits: 2 })}`,
        money(row.total),
        money(row.balance),
      ]),
    );
  };

  return (
    <div className="d-flex flex-column gap-4">
      {error && <CAlert color="danger" className="mb-0 py-2 small">{error}</CAlert>}

      {/* 1. Borç / Alacak Özet Raporu */}
      <CCard className="border">
        <CCardBody className="d-flex flex-column gap-3">
          <div className="d-flex align-items-center justify-content-between flex-wrap gap-2">
            <div>
              <h3 className="h6 mb-0">Borç / Alacak Özet Raporu</h3>
              <small className="text-body-secondary">Dönem (yıl) bazlı aylık borç, alacak ve bakiye özeti (TL)</small>
            </div>
            <div className="d-flex align-items-center gap-2">
              <CFormSelect
                id="party-report-year"
                size="sm"
                style={{ width: '6.5rem' }}
                value={String(year)}
                onChange={event => setYear(Number(event.target.value))}
                aria-label="Rapor dönemi (yıl)"
              >
                {(report?.availableYears ?? [year]).map(y => (
                  <option key={y} value={String(y)}>{y}</option>
                ))}
              </CFormSelect>
              <CButton
                type="button"
                size="sm"
                color="light"
                className="tasko-btn-outline"
                disabled={!report || loading}
                onClick={exportMonthly}
              >
                <Download size={14} aria-hidden="true" />
                <span>Excel'e Dışa Aktar</span>
              </CButton>
            </div>
          </div>

          {loading && !report ? (
            <div className="py-3 text-center"><CSpinner size="sm" /></div>
          ) : (
            <div className="table-responsive">
              <CTable small hover className="mb-0">
                <CTableHead>
                  <CTableRow>
                    <CTableHeaderCell>Ay</CTableHeaderCell>
                    <CTableHeaderCell className="text-end">Borç Toplam</CTableHeaderCell>
                    <CTableHeaderCell className="text-end">Alacak Toplam</CTableHeaderCell>
                    <CTableHeaderCell className="text-end">Bakiye</CTableHeaderCell>
                    <CTableHeaderCell className="text-center">B/A</CTableHeaderCell>
                  </CTableRow>
                </CTableHead>
                <CTableBody>
                  {(report?.monthlyDebtCredit ?? []).map(row => (
                    <CTableRow key={row.month}>
                      <CTableDataCell>{monthNames[row.month - 1] ?? row.month}</CTableDataCell>
                      <CTableDataCell className="text-end">{money(row.debitTotal)} TL</CTableDataCell>
                      <CTableDataCell className="text-end">{money(row.creditTotal)} TL</CTableDataCell>
                      <CTableDataCell className="text-end">{money(row.balance)} TL</CTableDataCell>
                      <CTableDataCell className="text-center">{row.direction}</CTableDataCell>
                    </CTableRow>
                  ))}
                </CTableBody>
                <CTableFoot>
                  <CTableRow className="fw-semibold">
                    <CTableDataCell>Toplam</CTableDataCell>
                    <CTableDataCell className="text-end">{money(totalDebit)} TL</CTableDataCell>
                    <CTableDataCell className="text-end">{money(totalCredit)} TL</CTableDataCell>
                    <CTableDataCell className="text-end">{money(Math.abs(netBalance))} TL</CTableDataCell>
                    <CTableDataCell className="text-center">{netDirection}</CTableDataCell>
                  </CTableRow>
                </CTableFoot>
              </CTable>
            </div>
          )}
        </CCardBody>
      </CCard>

      {/* 2. Hareket Durum Özet Raporu */}
      <CCard className="border">
        <CCardBody className="d-flex flex-column gap-3">
          <div className="d-flex align-items-center justify-content-between flex-wrap gap-2">
            <div>
              <h3 className="h6 mb-0">Hareket Durum Özet Raporu ({year})</h3>
              <small className="text-body-secondary">Hareket türüne göre borç, alacak, dağılım yüzdesi ve bakiye (TL)</small>
            </div>
            <CButton
              type="button"
              size="sm"
              color="light"
              className="tasko-btn-outline"
              disabled={!report || loading}
              onClick={exportMovementStatus}
            >
              <Download size={14} aria-hidden="true" />
              <span>Excel'e Dışa Aktar</span>
            </CButton>
          </div>

          <div className="table-responsive">
            <CTable small hover className="mb-0">
              <CTableHead>
                <CTableRow>
                  <CTableHeaderCell>Hareket Türü</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Borç</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Alacak</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">%</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Toplam</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Bakiye</CTableHeaderCell>
                </CTableRow>
              </CTableHead>
              <CTableBody>
                {(report?.movementStatuses ?? []).map(row => (
                  <CTableRow key={row.category}>
                    <CTableDataCell>{row.category}</CTableDataCell>
                    <CTableDataCell className="text-end">{money(row.debit)} TL</CTableDataCell>
                    <CTableDataCell className="text-end">{money(row.credit)} TL</CTableDataCell>
                    <CTableDataCell className="text-end">%{row.percentage.toLocaleString('tr-TR', { maximumFractionDigits: 2 })}</CTableDataCell>
                    <CTableDataCell className="text-end">{money(row.total)} TL</CTableDataCell>
                    <CTableDataCell className="text-end">{money(row.balance)} TL</CTableDataCell>
                  </CTableRow>
                ))}
              </CTableBody>
            </CTable>
          </div>
        </CCardBody>
      </CCard>

      {/* 3. Hesap Ekstresi */}
      <CCard className="border">
        <CCardBody className="d-flex flex-column gap-3">
          <div>
            <h3 className="h6 mb-0">Hesap Ekstresi</h3>
            <small className="text-body-secondary">Tüm cari hareket satırları (en yeniden eskiye)</small>
          </div>
          <div className="table-responsive">
            <CTable small hover className="mb-0" id={resource === 'Customers' ? 'customer-statement' : 'supplier-statement'}>
              <CTableHead>
                <CTableRow>
                  <CTableHeaderCell>Tarih</CTableHeaderCell>
                  <CTableHeaderCell>İşlem</CTableHeaderCell>
                  <CTableHeaderCell>Belge</CTableHeaderCell>
                  <CTableHeaderCell className="text-end">Tutar</CTableHeaderCell>
                  <CTableHeaderCell>Ödeme</CTableHeaderCell>
                  <CTableHeaderCell>Not</CTableHeaderCell>
                </CTableRow>
              </CTableHead>
              <CTableBody>
                {entries.length === 0 && (
                  <CTableRow>
                    <CTableDataCell colSpan={6} className="text-body-secondary">Ekstre boş.</CTableDataCell>
                  </CTableRow>
                )}
                {entries.map(entry => (
                  <CTableRow key={entry.id}>
                    <CTableDataCell>{new Date(entry.transactionDate).toLocaleDateString('tr-TR')}</CTableDataCell>
                    <CTableDataCell>{entryLabels[entry.entryType] ?? entry.entryType}</CTableDataCell>
                    <CTableDataCell>{entry.documentNo || '—'}</CTableDataCell>
                    <CTableDataCell className="text-end">{money(entry.amount)} TL</CTableDataCell>
                    <CTableDataCell>{(entry.paymentMethod && methodLabels[entry.paymentMethod]) || '—'}</CTableDataCell>
                    <CTableDataCell>{entry.note || '—'}</CTableDataCell>
                  </CTableRow>
                ))}
              </CTableBody>
            </CTable>
          </div>
        </CCardBody>
      </CCard>
    </div>
  );
}
