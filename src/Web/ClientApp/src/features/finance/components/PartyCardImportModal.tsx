import { useState, type FormEvent } from 'react';
import { CButton, CFormInput, CFormLabel, CTable, CTableBody, CTableDataCell, CTableHead, CTableHeaderCell, CTableRow } from '@coreui/react';
import { Download } from 'lucide-react';
import { errorText } from '../../../shared/api/httpClient';
import { ErpQuickModal, ErpStatusBadge } from '../../../shared/components/coreui';
import { downloadPartyTemplate, importPartyCards, type PartyCardImportResult, type PartyResource } from '../api/financeApi';

/** 4.12: Müşteri / tedarikçi kartlarını aktarım şablonundan alır. Önce önizler; tek satır hatalıysa hiçbir kart yazılmaz. */
export function PartyCardImportModal({ resource, onClose, onImported }: {
  resource: PartyResource;
  onClose: () => void;
  onImported: (count: number) => void;
}) {
  const [file, setFile] = useState<File | null>(null);
  const [result, setResult] = useState<PartyCardImportResult | null>(null);
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);
  const noun = resource === 'Customers' ? 'Müşteri' : 'Tedarikçi';

  const run = async (dryRun: boolean) => {
    if (!file) return;
    setSaving(true);
    setError('');
    try {
      const next = await importPartyCards(resource, file, dryRun);
      setResult(next);
      if (next.imported) onImported(next.rows.length);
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
      await downloadPartyTemplate(resource);
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const canImport = result !== null && !result.imported && result.errorCount === 0 && result.validCount > 0;

  return (
    <ErpQuickModal
      visible
      size="lg"
      title={`Excel'den ${noun} Kartı Aktar`}
      onClose={onClose}
      footer={(
        <>
          <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={onClose}>
            {result?.imported ? 'Kapat' : 'Vazgeç'}
          </CButton>
          {canImport ? (
            <CButton id="party-import-commit" type="button" size="sm" color="primary" disabled={saving} onClick={() => run(false)}>
              {result.validCount} Kartı Aktar
            </CButton>
          ) : !result?.imported && (
            <CButton id="party-import-preview" type="submit" form="party-import-form" size="sm" color="primary" disabled={saving || !file}>
              Önizle
            </CButton>
          )}
        </>
      )}
    >
      <form id="party-import-form" className="d-flex flex-column gap-3" onSubmit={preview}>
        <small className="text-body-secondary">
          Müşteri Kartı Aktarım Şablonu kolonlarıyla doldurun. Önce önizleyin; tek satır hatalıysa hiçbir kart yazılmaz. Boş kodlar seriden verilir.
        </small>
        {error && <div className="alert alert-danger mb-0 py-2 small" role="alert">{error}</div>}
        <div className="d-flex align-items-end gap-2 flex-wrap">
          <div className="flex-grow-1">
            <CFormLabel htmlFor="party-import-file">Excel dosyası</CFormLabel>
            <CFormInput
              id="party-import-file"
              type="file"
              size="sm"
              accept=".xlsx"
              onChange={event => {
                setFile(event.target.files?.[0] ?? null);
                setResult(null);
              }}
            />
          </div>
          <CButton id="party-import-template" type="button" size="sm" color="light" className="tasko-btn-outline" onClick={template}>
            <Download size={14} aria-hidden="true" />
            <span>Şablonu İndir</span>
          </CButton>
        </div>

        {result && (
          <>
            <div className={`alert mb-0 py-2 small ${result.imported ? 'alert-success' : result.errorCount > 0 ? 'alert-danger' : 'alert-info'}`} role="status">
              {result.imported
                ? `${result.rows.length} kart aktarıldı.`
                : result.errorCount > 0
                  ? `${result.errorCount} satırda hata var. Dosyayı düzeltip tekrar önizleyin; hiçbir kart yazılmadı.`
                  : `${result.validCount} satır geçerli. Aktarmak için onaylayın.`}
            </div>
            <div className="table-responsive" style={{ maxHeight: '22rem' }}>
              <CTable small hover className="mb-0" id="party-import-rows">
                <CTableHead>
                  <CTableRow>
                    <CTableHeaderCell>Satır</CTableHeaderCell>
                    <CTableHeaderCell>Kod</CTableHeaderCell>
                    <CTableHeaderCell>Ad</CTableHeaderCell>
                    <CTableHeaderCell>Durum</CTableHeaderCell>
                  </CTableRow>
                </CTableHead>
                <CTableBody>
                  {result.rows.map(row => (
                    <CTableRow key={row.rowNumber}>
                      <CTableDataCell>{row.rowNumber}</CTableDataCell>
                      <CTableDataCell>{row.code || (result.imported ? '—' : 'Otomatik')}</CTableDataCell>
                      <CTableDataCell>{row.name || '—'}</CTableDataCell>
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
