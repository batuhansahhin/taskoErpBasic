import { useState, type FormEvent } from 'react';
import { CButton, CFormInput, CFormLabel, CTable, CTableBody, CTableDataCell, CTableHead, CTableHeaderCell, CTableRow } from '@coreui/react';
import { Download } from 'lucide-react';
import { errorText } from '../../../shared/api/httpClient';
import { ErpQuickModal, ErpStatusBadge } from '../../../shared/components/coreui';
import { downloadFinanceTemplate, importFinanceFile, type FinanceImportResource, type FinanceImportResult } from '../api/financeApi';

const texts: Record<FinanceImportResource, { title: string; hint: string; column: string; noun: string; done: (count: number) => string }> = {
  ExpenseCards: {
    title: "Excel'den Masraf Kartı Aktar",
    hint: 'Masraf Kartı Aktarım Şablonu kolonlarıyla doldurun. Boş kodlar 770 serisinden verilir; boş KDV %20 sayılır.',
    column: 'Kod / Ad',
    noun: 'kart',
    done: count => `${count} masraf kartı aktarıldı.`,
  },
  FinanceDocuments: {
    title: "Excel'den Finans Fişi Aktar",
    hint: 'Her satır bir fiş satırıdır; aynı "Fiş Grubu" değerini taşıyan satırlar tek fiş olur. Kartlar koduyla eşlenir. '
      + 'Tahsilat, tediye, havale ve masraf fişinde "Tutar", virman ve cari devirde "Borç" / "Alacak" doldurulur. Fişler taslak olarak açılır; kontrol edip "İşle" ile deftere yazın.',
    column: 'Fiş',
    noun: 'satır',
    done: count => `${count} taslak fiş oluşturuldu.`,
  },
};

/** Masraf kartı / finans fişi Excel aktarımı. Önce önizler; tek satır hatalıysa hiçbir kayıt yazılmaz. */
export function FinanceImportModal({ resource, onClose, onImported }: {
  resource: FinanceImportResource;
  onClose: () => void;
  onImported: (result: FinanceImportResult) => void;
}) {
  const [file, setFile] = useState<File | null>(null);
  const [result, setResult] = useState<FinanceImportResult | null>(null);
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);
  const text = texts[resource];
  const id = resource === 'ExpenseCards' ? 'expense-card-import' : 'finance-document-import';

  const run = async (dryRun: boolean) => {
    if (!file) return;
    setSaving(true);
    setError('');
    try {
      const next = await importFinanceFile(resource, file, dryRun);
      setResult(next);
      if (next.imported) onImported(next);
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const preview = (event: FormEvent) => {
    event.preventDefault();
    void run(true);
  };

  const template = async () => {
    setError('');
    try {
      await downloadFinanceTemplate(resource);
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const canImport = result !== null && !result.imported && result.errorCount === 0 && result.validCount > 0;

  return (
    <ErpQuickModal
      visible
      size="lg"
      title={text.title}
      onClose={onClose}
      footer={(
        <>
          <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={onClose}>
            {result?.imported ? 'Kapat' : 'Vazgeç'}
          </CButton>
          {canImport ? (
            <CButton id={`${id}-commit`} type="button" size="sm" color="primary" disabled={saving} onClick={() => run(false)}>
              {result.validCount} {text.noun === 'kart' ? 'Kartı' : 'Satırı'} Aktar
            </CButton>
          ) : !result?.imported && (
            <CButton id={`${id}-preview`} type="submit" form={`${id}-form`} size="sm" color="primary" disabled={saving || !file}>
              Önizle
            </CButton>
          )}
        </>
      )}
    >
      <form id={`${id}-form`} className="d-flex flex-column gap-3" onSubmit={preview}>
        <small className="text-body-secondary">{text.hint} Önce önizleyin; tek satır hatalıysa hiçbir kayıt yazılmaz.</small>
        {error && <div className="alert alert-danger mb-0 py-2 small" role="alert">{error}</div>}
        <div className="d-flex align-items-end gap-2 flex-wrap">
          <div className="flex-grow-1">
            <CFormLabel htmlFor={`${id}-file`}>Excel dosyası</CFormLabel>
            <CFormInput
              id={`${id}-file`}
              type="file"
              size="sm"
              accept=".xlsx"
              onChange={event => {
                setFile(event.target.files?.[0] ?? null);
                setResult(null);
              }}
            />
          </div>
          <CButton id={`${id}-template`} type="button" size="sm" color="light" className="tasko-btn-outline" onClick={template}>
            <Download size={14} aria-hidden="true" />
            <span>Şablonu İndir</span>
          </CButton>
        </div>

        {result && (
          <>
            <div className={`alert mb-0 py-2 small ${result.imported ? 'alert-success' : result.errorCount > 0 ? 'alert-danger' : 'alert-info'}`} role="status">
              {result.imported
                ? `${text.done(result.created.length)} ${result.created.join(', ')}`
                : result.errorCount > 0
                  ? `${result.errorCount} satırda hata var. Dosyayı düzeltip tekrar önizleyin; hiçbir kayıt yazılmadı.`
                  : `${result.validCount} satır geçerli. Aktarmak için onaylayın.`}
            </div>
            <div className="table-responsive" style={{ maxHeight: '22rem' }}>
              <CTable small hover className="mb-0" id={`${id}-rows`}>
                <CTableHead>
                  <CTableRow>
                    <CTableHeaderCell>Satır</CTableHeaderCell>
                    <CTableHeaderCell>{text.column}</CTableHeaderCell>
                    <CTableHeaderCell>Durum</CTableHeaderCell>
                  </CTableRow>
                </CTableHead>
                <CTableBody>
                  {result.rows.map(row => (
                    <CTableRow key={row.rowNumber}>
                      <CTableDataCell>{row.rowNumber}</CTableDataCell>
                      <CTableDataCell>{row.label || '—'}</CTableDataCell>
                      <CTableDataCell>
                        {row.isValid
                          ? <ErpStatusBadge tone="success" label={result.imported ? 'Aktarıldı' : 'Geçerli'} />
                          : (
                            <div className="d-flex flex-column gap-1">
                              <ErpStatusBadge tone="danger" label="Hatalı" />
                              {row.errors.map(message => <small key={message} className="text-danger-emphasis">{message}</small>)}
                            </div>
                          )}
                      </CTableDataCell>
                    </CTableRow>
                  ))}
                </CTableBody>
              </CTable>
            </div>
          </>
        )}
      </form>
    </ErpQuickModal>
  );
}
