import { useEffect, useState } from 'react';

const documentType = 'ManualEntry';

async function api(path, options = {}) {
  const response = await fetch(path, {
    credentials: 'include',
    headers: { 'Content-Type': 'application/json', ...(options.headers ?? {}) },
    ...options,
  });

  if (!response.ok) {
    const body = await response.json().catch(() => ({}));
    const error = new Error(body.title || 'İstek başarısız.');
    error.body = body;
    throw error;
  }

  if (response.status === 204) return null;
  const text = await response.text();
  return text ? JSON.parse(text) : null;
}

function today() {
  const now = new Date();
  const local = new Date(now.getTime() - now.getTimezoneOffset() * 60000);
  return local.toISOString().slice(0, 10);
}

function errorText(error) {
  const errors = error.body?.errors;
  if (!errors) return error.message;
  return Object.values(errors).flat().join(' ');
}

function emptyLine(stockCardId = '') {
  return { key: crypto.randomUUID(), stockCardId, quantity: '', unitCost: '' };
}

export function StockEntryPage({ title = 'Manuel Giriş', type = documentType }) {
  const [lookups, setLookups] = useState({ warehouses: [], stockCards: [] });
  const [rows, setRows] = useState([]);
  const [date, setDate] = useState(today);
  const [warehouseId, setWarehouseId] = useState('');
  const [description, setDescription] = useState('');
  const [lines, setLines] = useState([emptyLine()]);
  const [message, setMessage] = useState('');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);

  const load = async () => {
    const [lookupResult, listResult] = await Promise.all([
      api('/api/StockEntries/lookups'),
      api(`/api/StockEntries?documentType=${type}`),
    ]);
    setLookups(lookupResult);
    setRows(listResult);
    setWarehouseId(current => current || String(lookupResult.warehouses[0]?.id ?? ''));
    setLines(current => (
      current.some(line => line.stockCardId)
        ? current
        : [emptyLine(String(lookupResult.stockCards[0]?.id ?? ''))]
    ));
  };

  useEffect(() => {
    load().catch(reason => setError(errorText(reason)));
  }, [type]);

  const updateLine = (key, field, value) => {
    setLines(current => current.map(line => line.key === key ? { ...line, [field]: value } : line));
  };

  const save = async (event) => {
    event.preventDefault();
    setSaving(true);
    setError('');
    setMessage('');
    try {
      await api('/api/StockEntries', {
        method: 'POST',
        body: JSON.stringify({
          documentType: type,
          documentDate: date,
          warehouseId: Number(warehouseId),
          description,
          lines: lines.map(line => ({
            stockCardId: Number(line.stockCardId),
            quantity: Number(line.quantity),
            unitCost: Number(line.unitCost || 0),
          })),
        }),
      });
      setDescription('');
      setLines([emptyLine(String(lookups.stockCards[0]?.id ?? ''))]);
      setMessage('Taslak kaydedildi. Stok ve cari henüz değişmedi.');
      await load();
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  const post = async (id) => {
    setError('');
    setMessage('');
    try {
      await api(`/api/StockEntries/${id}/post`, { method: 'POST' });
      setMessage('Belge işlendi. Stok arttı, cari hareketi oluşmadı.');
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  return (
    <div>
      <h2>{title}</h2>
      <p>Taslak stok yazmaz. İşle, stok defterine giriş yazar ve cariye dokunmaz.</p>
      {error && <p role="alert">{error}</p>}
      {message && <p>{message}</p>}

      <form id="stock-entry-form" onSubmit={save}>
        <label>
            Tarih
            <input id="stock-entry-date" type="date" value={date} onChange={event => setDate(event.target.value)} required />
          </label>
          <label>
            Depo
            <select id="stock-entry-warehouse" value={warehouseId} onChange={event => setWarehouseId(event.target.value)} required>
              {lookups.warehouses.map(warehouse => (
                <option key={warehouse.id} value={warehouse.id}>{warehouse.title}</option>
              ))}
            </select>
          </label>
        <label>
          Açıklama
          <input value={description} maxLength={500} onChange={event => setDescription(event.target.value)} />
        </label>

        <table>
          <thead>
            <tr>
              <th>Stok kartı</th>
              <th>Miktar</th>
              <th>Birim maliyet</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            {lines.map(line => (
              <tr key={line.key}>
                <td>
                  <select value={line.stockCardId} onChange={event => updateLine(line.key, 'stockCardId', event.target.value)} required>
                    {lookups.stockCards.map(card => (
                      <option key={card.id} value={card.id}>{card.title}</option>
                    ))}
                  </select>
                </td>
                <td>
                  <input type="number" min="0.0001" step="0.0001" value={line.quantity} onChange={event => updateLine(line.key, 'quantity', event.target.value)} required />
                </td>
                <td>
                  <input type="number" min="0" step="0.01" value={line.unitCost} onChange={event => updateLine(line.key, 'unitCost', event.target.value)} />
                </td>
                <td>
                  <button type="button" className="secondary" onClick={() => setLines(current => current.filter(item => item.key !== line.key))} disabled={lines.length === 1}>Sil</button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
        <button type="button" className="secondary" onClick={() => setLines(current => [...current, emptyLine(String(lookups.stockCards[0]?.id ?? ''))])}>Satır ekle</button>
        <button id="stock-entry-save" type="submit" disabled={saving}>Kaydet</button>
      </form>

      <table id="stock-entry-list">
        <thead>
          <tr>
            <th>Belge no</th>
            <th>Tarih</th>
            <th>Depo</th>
            <th>Durum</th>
            <th>Miktar</th>
            <th>İşlenen stok</th>
            <th>Cari hareket</th>
            <th></th>
          </tr>
        </thead>
        <tbody>
          {rows.length === 0 && (
            <tr>
              <td colSpan={8}>Kayıt yok.</td>
            </tr>
          )}
          {rows.map(row => (
            <tr key={row.id}>
              <td>{row.documentNo}</td>
              <td>{row.documentDate}</td>
              <td>{row.warehouseName}</td>
              <td>{row.status === 'Posted' ? 'İşlendi' : 'Taslak'}</td>
              <td>{row.totalQuantity}</td>
              <td>{row.postedStockQuantity}</td>
              <td>{row.currentAccountEntryCount}</td>
              <td>
                {row.status === 'Draft' && (
                  <button type="button" onClick={() => post(row.id)}>İşle</button>
                )}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
