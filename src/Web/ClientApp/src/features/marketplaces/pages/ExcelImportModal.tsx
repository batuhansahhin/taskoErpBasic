import { useState, type FormEvent } from 'react';
import {
  CBadge,
  CButton,
  CFormInput,
  CFormLabel,
  CTable,
  CTableBody,
  CTableDataCell,
  CTableHead,
  CTableHeaderCell,
  CTableRow,
} from '@coreui/react';
import { Download } from 'lucide-react';
import { errorText } from '../../../shared/api/httpClient';
import { ErpQuickModal } from '../../../shared/components/coreui';
import { downloadOrderExcel, importOrderExcel, previewOrderExcel } from '../api/marketplaceApi';

type PreviewRow = { rowNumber: number; orderNumber: string; isValid: boolean; error?: string; documentNo?: string };

export function ExcelImportModal({ onClose, onImported }: { onClose: () => void; onImported: (count: number) => void }) {
  const [file, setFile] = useState<File | null>(null);
  const [rows, setRows] = useState<PreviewRow[]>([]);
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);

  const preview = async (event: FormEvent) => {
    event.preventDefault();
    if (!file) return;
    setSaving(true);
    setError('');
    try {
      setRows(await previewOrderExcel(file) as PreviewRow[]);
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const commit = async () => {
    if (!file) return;
    setSaving(true);
    setError('');
    try {
      const imported = await importOrderExcel(file) as PreviewRow[];
      setRows(imported);
      onImported(imported.filter(row => row.isValid && row.documentNo).length);
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const hasValid = rows.some(row => row.isValid);

  return (
    <ErpQuickModal
      visible
      size="lg"
      title="Excel'den Sipariş Yükle"
      onClose={onClose}
      footer={(
        <>
          <CButton type="button" size="sm" color="light" className="tasko-btn-outline" onClick={onClose}>Vazgeç</CButton>
          {rows.length > 0 ? (
            <CButton id="excel-commit" type="button" size="sm" color="primary" disabled={saving || !hasValid} onClick={commit}>
              Geçerli Siparişleri Al
            </CButton>
          ) : (
            <CButton id="excel-preview" type="submit" form="excel-import-form" size="sm" color="primary" disabled={saving || !file}>
              Önizle
            </CButton>
          )}
        </>
      )}
    >
      <div className="d-flex flex-column gap-3">
        {error && <div className="alert alert-danger mb-0 py-2 small" role="alert">{error}</div>}
        <p className="small text-body-secondary mb-0">
          Kolonlar: SiparisNo, Kanal, MusteriAdi, Telefon, Il, Ilce, Adres, KargoKodu, Barkod, Adet, BirimFiyat.
          Aynı sipariş numarası tek siparişte birleşir. Kanal Trendyol, Hepsiburada veya Çiçeksepeti olmalıdır.
        </p>
        <div>
          <CButton
            id="excel-template"
            type="button"
            size="sm"
            color="light"
            className="tasko-btn-outline"
            onClick={() => downloadOrderExcel('/api/orders/excel-template', 'siparis-sablonu.xlsx').catch(reason => setError(errorText(reason)))}
          >
            <Download size={14} aria-hidden="true" />
            <span>Örnek Şablonu İndir</span>
          </CButton>
        </div>
        <form id="excel-import-form" className="tasko-calm-form" onSubmit={preview}>
          <CFormLabel htmlFor="excel-file">Dosya (.xlsx)</CFormLabel>
          <CFormInput
            id="excel-file"
            type="file"
            size="sm"
            accept=".xlsx"
            required
            onChange={event => { setFile(event.target.files?.[0] ?? null); setRows([]); }}
          />
        </form>
        {rows.length > 0 && (
          <div className="table-responsive" style={{ maxHeight: 360 }}>
            <CTable id="excel-preview-table" small hover className="tasko-cui-table mb-0">
              <CTableHead>
                <CTableRow>
                  <CTableHeaderCell>Satır</CTableHeaderCell>
                  <CTableHeaderCell>Sipariş</CTableHeaderCell>
                  <CTableHeaderCell>Durum</CTableHeaderCell>
                  <CTableHeaderCell>Açıklama</CTableHeaderCell>
                </CTableRow>
              </CTableHead>
              <CTableBody>
                {rows.map(row => (
                  <CTableRow key={row.rowNumber}>
                    <CTableDataCell className="font-monospace">{row.rowNumber}</CTableDataCell>
                    <CTableDataCell>{row.orderNumber || '—'}</CTableDataCell>
                    <CTableDataCell>
                      <CBadge color={row.isValid ? 'success' : 'danger'}>{row.isValid ? 'Geçerli' : 'Hatalı'}</CBadge>
                    </CTableDataCell>
                    <CTableDataCell className="small">{row.error || row.documentNo || '—'}</CTableDataCell>
                  </CTableRow>
                ))}
              </CTableBody>
            </CTable>
          </div>
        )}
      </div>
    </ErpQuickModal>
  );
}
