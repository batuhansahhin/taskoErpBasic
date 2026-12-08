import { useEffect, useState } from 'react';
import { errorText } from '../../shared/api/httpClient';
import {
  listB2CStorefrontCategories,
  saveB2CStorefrontCategory,
  type B2CStorefrontCategory,
} from './api/b2cAdminApi';

export function B2CStorefrontCategoriesPage() {
  const [rows, setRows] = useState<B2CStorefrontCategory[]>([]);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');

  const load = () => listB2CStorefrontCategories()
    .then(setRows)
    .catch(reason => setError(errorText(reason)));

  useEffect(() => {
    load();
  }, []);

  const patch = (id: number, next: Partial<B2CStorefrontCategory>) => {
    setRows(current => current.map(row => row.id === id ? { ...row, ...next } : row));
  };

  const save = async (row: B2CStorefrontCategory) => {
    setError('');
    setMessage('');
    try {
      const saved = await saveB2CStorefrontCategory(row.id, {
        isVisibleOnB2C: row.isVisibleOnB2C,
        b2CMenuOrder: Number(row.b2CMenuOrder || 0),
        b2CDisplayName: row.collectionBadge || row.b2CDisplayName || null,
        showAsCollectionBubble: Boolean(row.collectionBadge),
        collectionBadge: row.collectionBadge || null,
      });
      setRows(current => current.map(item => item.id === row.id ? saved : item));
      setMessage(`${row.name} kaydedildi.`);
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  return (
    <div>
      <h2>Vitrin Kategorileri</h2>
      <p>Kategorilerin vitrin görünürlüğü, menü sırası ve koleksiyon balonu.</p>
      {error && <p role="alert">{error}</p>}
      {message && <p>{message}</p>}
      <div className="table-scroll">
        <table id="b2c-storefront-categories">
          <thead>
            <tr>
              <th>Kod</th>
              <th>Ad</th>
              <th>Ürün</th>
              <th>Vitrinde</th>
              <th>Menü sırası</th>
              <th>Koleksiyon balonu</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            {rows.length === 0 && <tr><td colSpan={7}>Kategori yok.</td></tr>}
            {rows.map(row => (
              <tr key={row.id}>
                <td>{row.code}</td>
                <td>{row.name}</td>
                <td>{row.productCount}</td>
                <td>
                  <input
                    type="checkbox"
                    role="switch"
                    aria-label={`${row.name} vitrinde`}
                    checked={row.isVisibleOnB2C}
                    onChange={event => patch(row.id, { isVisibleOnB2C: event.target.checked })}
                  />
                </td>
                <td>
                  <input
                    type="number"
                    min="0"
                    aria-label={`${row.name} menü sırası`}
                    value={row.b2CMenuOrder}
                    onChange={event => patch(row.id, { b2CMenuOrder: Number(event.target.value || 0) })}
                  />
                </td>
                <td>
                  <input
                    aria-label={`${row.name} koleksiyon balonu`}
                    value={row.collectionBadge || ''}
                    placeholder="Yeni / Hediye / İndirim"
                    maxLength={40}
                    onChange={event => patch(row.id, { collectionBadge: event.target.value })}
                  />
                </td>
                <td><button type="button" onClick={() => save(row)}>Kaydet</button></td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
