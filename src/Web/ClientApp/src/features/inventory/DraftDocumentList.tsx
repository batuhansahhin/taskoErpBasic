import { useEffect, useState } from 'react';
import { errorText } from '../../shared/api/httpClient';
import { type StockEntryListItem, listStockEntries, postStockEntry } from './api/inventoryApi';

export function DraftDocumentList({ documentType, refreshKey, onPosted }: { documentType: string; refreshKey: number; onPosted: (documentNo: string) => void }) {
  const [rows, setRows] = useState<StockEntryListItem[]>([]);
  const [error, setError] = useState('');

  const load = () => {
    listStockEntries(documentType).then(setRows).catch(reason => setError(errorText(reason)));
  };

  useEffect(() => {
    load();
  }, [documentType, refreshKey]);

  const post = async (row: StockEntryListItem) => {
    setError('');
    try {
      await postStockEntry(row.id);
      onPosted(row.documentNo);
      load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  return (
    <div>
      {error && <p role="alert">{error}</p>}
      <table id={`${documentType}-drafts`}>
        <thead>
          <tr><th>Belge</th><th>Tarih</th><th>Durum</th><th>Miktar</th><th></th></tr>
        </thead>
        <tbody>
          {rows.length === 0 && <tr><td colSpan={5}>Kayıt yok.</td></tr>}
          {rows.map(row => (
            <tr key={row.id}>
              <td>{row.documentNo}</td>
              <td>{row.documentDate}</td>
              <td>{row.status === 'Posted' ? 'İşlendi' : 'Taslak'}</td>
              <td>{row.totalQuantity}</td>
              <td>{row.status === 'Draft' && <button type="button" onClick={() => post(row)}>İşle</button>}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
