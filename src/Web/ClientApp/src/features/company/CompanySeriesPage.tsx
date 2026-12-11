import { type FormEvent, useEffect, useState } from 'react';
import {
  CAlert,
  CButton,
  CCard,
  CCardBody,
  CCardFooter,
  CCardHeader,
  CFormInput,
  CFormSelect,
  CSpinner,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { ErpPageHeader } from '../../shared/components/coreui';
import type { CompanySeries } from './api/companyApi';
import { useCompanyProfile } from './useCompanyProfile';

/** Sunucunun verdiği sıradaki sayıyı yeni önek ve hane ile gösterir (NumberSeriesCatalog.Format: `ÖNEK-0001`). */
function preview(row: CompanySeries) {
  const sequence = /(\d+)$/.exec(row.nextNumber)?.[1] ?? '1';
  const number = String(Number(sequence));
  const body = number.padStart(row.digits, '0');
  const prefix = row.prefix.trim();
  return prefix ? `${prefix}-${body}` : body;
}

/** Kart numaraları (NumberSeriesCatalog); geri kalan seriler fiş numaralarıdır. */
const cardSeriesKeys = new Set(['Customer', 'Supplier', 'CashAccount', 'BankAccount', 'Bank', 'ExpenseCard']);

const kindText = {
  card: { title: 'Kart Açma', subtitle: 'Yeni kartlara verilecek kodun öneki ve hane sayısı', column: 'Kart' },
  document: { title: 'Fiş Kalıpları', subtitle: 'Yeni fişlere verilecek numaranın öneki ve hane sayısı', column: 'Fiş' },
} as const;

export function CompanySeriesPage({ kind }: { kind: 'card' | 'document' }) {
  const { profile, error, message, saving, save } = useCompanyProfile();
  const [rows, setRows] = useState<CompanySeries[] | null>(null);

  useEffect(() => {
    if (profile) setRows((profile.series ?? []).filter(item => cardSeriesKeys.has(item.key) === (kind === 'card')));
  }, [profile, kind]);

  const original = new Map((profile?.series ?? []).map(item => [item.key, item]));
  const changed = (rows ?? []).filter(row => {
    const before = original.get(row.key);
    return !before || before.prefix !== row.prefix || before.digits !== row.digits;
  });

  const update = (key: string, next: Partial<Pick<CompanySeries, 'prefix' | 'digits'>>) =>
    setRows(current => (current ?? []).map(item => (item.key === key ? { ...item, ...next } : item)));

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    if (changed.length === 0) return;
    await save(
      { series: changed.map(row => ({ key: row.key, prefix: row.prefix.trim(), digits: row.digits })) },
      `${changed.length} kalıp kaydedildi.`,
    );
  };

  return (
    <div className="d-flex flex-column gap-3">
      <ErpPageHeader title={kindText[kind].title} subtitle={kindText[kind].subtitle} />

      {error && <CAlert color="danger" className="mb-0">{error}</CAlert>}
      {message && <CAlert color="success" className="mb-0">{message}</CAlert>}

      {!rows ? (
        !error && <div className="d-flex align-items-center gap-2 text-body-secondary"><CSpinner size="sm" /> Yükleniyor...</div>
      ) : (
        <form id="company-series-form" onSubmit={submit}>
          <CCard className="tasko-cui-card">
            <CCardHeader className="bg-transparent">
              <small className="text-body-secondary">
                Önek en fazla 6 karakterdir (harf, rakam, nokta). Numara önek, tire ve sayıdan oluşur (ör. SF-000001); hane, sayının sıfırla tamamlanacağı uzunluktur.
                Değişiklik yalnız bundan sonra açılan kayıtlara uygulanır; mevcut numaralar değişmez.
              </small>
            </CCardHeader>
            <CCardBody className="p-0">
              <CTable hover responsive className="tasko-cui-table mb-0" id="company-series">
                <CTableHead>
                  <CTableRow>
                    <CTableHeaderCell>{kindText[kind].column}</CTableHeaderCell>
                    <CTableHeaderCell style={{ width: '9rem' }}>Önek</CTableHeaderCell>
                    <CTableHeaderCell style={{ width: '7rem' }}>Hane</CTableHeaderCell>
                    <CTableHeaderCell>Sıradaki numara</CTableHeaderCell>
                  </CTableRow>
                </CTableHead>
                <CTableBody>
                  {rows.map(row => (
                    <CTableRow key={row.key}>
                      <CTableDataCell><strong>{row.title}</strong></CTableDataCell>
                      <CTableDataCell>
                        <CFormInput
                          size="sm"
                          aria-label={`${row.title} önek`}
                          value={row.prefix}
                          maxLength={6}
                          pattern="[A-Za-z0-9.]*"
                          title="Yalnız harf, rakam ve nokta"
                          onChange={event => update(row.key, { prefix: event.target.value.toUpperCase() })}
                        />
                      </CTableDataCell>
                      <CTableDataCell>
                        <CFormSelect size="sm" aria-label={`${row.title} hane`} value={row.digits} onChange={event => update(row.key, { digits: Number(event.target.value) })}>
                          {Array.from({ length: 10 }, (_, index) => index + 1).map(value => <option key={value} value={value}>{value}</option>)}
                        </CFormSelect>
                      </CTableDataCell>
                      <CTableDataCell className="font-monospace">
                        {preview(row)}
                        {preview(row) !== row.nextNumber && <small className="text-body-secondary ms-2">(şu an {row.nextNumber})</small>}
                      </CTableDataCell>
                    </CTableRow>
                  ))}
                </CTableBody>
              </CTable>
            </CCardBody>
            <CCardFooter className="bg-transparent d-flex align-items-center justify-content-end gap-3 px-4 py-3">
              {changed.length > 0 && <small className="text-warning-emphasis">{changed.length} kalıpta kaydedilmemiş değişiklik var.</small>}
              <CButton id="company-series-save" type="submit" size="sm" color="primary" disabled={saving || changed.length === 0}>
                {saving ? 'Kaydediliyor...' : 'Kaydet'}
              </CButton>
            </CCardFooter>
          </CCard>
        </form>
      )}
    </div>
  );
}
