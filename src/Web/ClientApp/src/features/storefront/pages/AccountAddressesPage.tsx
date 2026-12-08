import { useEffect, useState, type FormEvent } from 'react';
import { Link, Navigate } from 'react-router-dom';
import { errorText } from '../../../shared/api/httpClient';
import {
  createStorefrontAddress,
  deleteStorefrontAddress,
  listStorefrontAddresses,
  readStorefrontSession,
  updateStorefrontAddress,
  type StorefrontAddress,
} from '../api/storefrontAccountApi';

const empty = {
  title: 'Ev',
  recipientName: '',
  phone: '',
  city: '',
  district: '',
  fullAddress: '',
  isDefault: true,
};

export function AccountAddressesPage() {
  const session = readStorefrontSession();
  const [rows, setRows] = useState<StorefrontAddress[]>([]);
  const [form, setForm] = useState(empty);
  const [editId, setEditId] = useState<number | null>(null);
  const [error, setError] = useState('');

  const load = () => listStorefrontAddresses().then(setRows).catch(reason => setError(errorText(reason)));

  useEffect(() => {
    if (session) load();
  }, [session?.accessToken]);

  if (!session) return <Navigate to="/giris" replace />;

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setError('');
    try {
      const body = {
        title: form.title,
        recipientName: form.recipientName,
        phone: form.phone || null,
        city: form.city,
        district: form.district || null,
        fullAddress: form.fullAddress,
        isDefault: form.isDefault,
      };
      if (editId) await updateStorefrontAddress(editId, body);
      else await createStorefrontAddress(body);
      setForm(empty);
      setEditId(null);
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  const edit = (row: StorefrontAddress) => {
    setEditId(row.id);
    setForm({
      title: row.title,
      recipientName: row.recipientName,
      phone: row.phone || '',
      city: row.city,
      district: row.district || '',
      fullAddress: row.fullAddress,
      isDefault: row.isDefault,
    });
  };

  const remove = async (id: number) => {
    setError('');
    try {
      await deleteStorefrontAddress(id);
      await load();
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  return (
    <section className="store-account">
      <h1>Adreslerim</h1>
      {error && <p role="alert">{error}</p>}
      <div className="store-account-orders">
        {rows.map(row => (
          <article key={row.id} className="store-account-card">
            <header>
              <strong>{row.title}</strong>
              {row.isDefault && <span className="badge">Varsayılan</span>}
            </header>
            <p>{row.recipientName}</p>
            <p>{row.fullAddress}</p>
            <p>{[row.district, row.city].filter(Boolean).join(' / ')}</p>
            <div className="store-account-actions">
              <button type="button" className="secondary" onClick={() => edit(row)}>Düzenle</button>
              <button type="button" className="secondary" onClick={() => remove(row.id)}>Sil</button>
              {!row.isDefault && (
                <button
                  type="button"
                  onClick={async () => {
                    await updateStorefrontAddress(row.id, { ...row, isDefault: true });
                    await load();
                  }}
                >
                  Varsayılan yap
                </button>
              )}
            </div>
          </article>
        ))}
      </div>
      <form className="store-account-form" onSubmit={submit}>
        <h2>{editId ? 'Adresi güncelle' : 'Yeni adres'}</h2>
        <label>
          Başlık
          <select value={form.title} onChange={event => setForm(current => ({ ...current, title: event.target.value }))}>
            <option value="Ev">Ev</option>
            <option value="İş">İş</option>
            <option value="Diğer">Diğer</option>
          </select>
        </label>
        <label>
          Alıcı
          <input required maxLength={200} value={form.recipientName} onChange={event => setForm(current => ({ ...current, recipientName: event.target.value }))} />
        </label>
        <label>
          Telefon
          <input maxLength={32} value={form.phone} onChange={event => setForm(current => ({ ...current, phone: event.target.value }))} />
        </label>
        <label>
          İl
          <input required maxLength={80} value={form.city} onChange={event => setForm(current => ({ ...current, city: event.target.value }))} />
        </label>
        <label>
          İlçe
          <input maxLength={80} value={form.district} onChange={event => setForm(current => ({ ...current, district: event.target.value }))} />
        </label>
        <label>
          Açık adres
          <textarea required maxLength={400} rows={3} value={form.fullAddress} onChange={event => setForm(current => ({ ...current, fullAddress: event.target.value }))} />
        </label>
        <label>
          <input type="checkbox" checked={form.isDefault} onChange={event => setForm(current => ({ ...current, isDefault: event.target.checked }))} />
          Varsayılan adres
        </label>
        <button type="submit">{editId ? 'Güncelle' : 'Kaydet'}</button>
      </form>
      <Link to="/hesabim/siparislerim">Siparişlerim</Link>
    </section>
  );
}
