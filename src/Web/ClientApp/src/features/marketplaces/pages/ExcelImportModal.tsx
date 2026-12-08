import { useState, type FormEvent } from 'react';
import { errorText } from '../../../shared/api/httpClient';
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

  return (
    <>
      <button type="button" className="drawer-backdrop modal-backdrop" aria-label="Kapat" onClick={onClose} />
      <div className="product-picker" role="dialog" aria-labelledby="excel-import-title">
        <header className="drawer-head">
          <h2 id="excel-import-title">Excel ile yükle</h2>
          <button type="button" className="secondary" onClick={onClose}>Kapat</button>
        </header>
        {error && <p role="alert">{error}</p>}
        <p>Kolonlar: SiparisNo, Kanal, MusteriAdi, Telefon, Il, Ilce, Adres, KargoKodu, Barkod, Adet, BirimFiyat. Aynı sipariş numarası tek siparişte birleşir. Kanal Trendyol, Hepsiburada veya Çiçeksepeti olmalıdır.</p>
        <button id="excel-template" type="button" className="secondary" onClick={() => downloadOrderExcel('/api/orders/excel-template', 'siparis-sablonu.xlsx').catch(reason => setError(errorText(reason)))}>Örnek Excel Şablonunu İndir</button>
        <form id="excel-import-form" onSubmit={preview}>
          <label>
            Dosya
            <input id="excel-file" type="file" accept=".xlsx" onChange={event => setFile(event.target.files?.[0] ?? null)} required />
          </label>
          <button id="excel-preview" type="submit" disabled={saving || !file}>Önizle</button>
        </form>
        {rows.length > 0 && (
          <>
            <div className="table-scroll">
              <table id="excel-preview-table">
                <thead>
                  <tr><th>Satır</th><th>Sipariş</th><th>Durum</th><th>Açıklama</th></tr>
                </thead>
                <tbody>
                  {rows.map(row => (
                    <tr key={row.rowNumber} style={{ background: row.isValid ? '#e8f6ee' : '#fde8e8' }}>
                      <td>{row.rowNumber}</td>
                      <td>{row.orderNumber || '—'}</td>
                      <td>{row.isValid ? 'Geçerli' : 'Hatalı'}</td>
                      <td>{row.error || row.documentNo || '—'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <button id="excel-commit" type="button" disabled={saving || !rows.some(row => row.isValid)} onClick={commit}>Geçerli siparişleri al</button>
          </>
        )}
      </div>
    </>
  );
}
