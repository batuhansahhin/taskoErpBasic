import { useEffect, useState } from 'react';
import { errorText } from '../../shared/api/httpClient';
import { getB2CCustomers, type B2CCustomersSummary } from './api/b2cAdminApi';

function money(value: number) {
  return Number(value || 0).toLocaleString('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

export function B2CCustomersPage() {
  const [data, setData] = useState<B2CCustomersSummary | null>(null);
  const [error, setError] = useState('');

  useEffect(() => {
    getB2CCustomers()
      .then(setData)
      .catch(reason => setError(errorText(reason)));
  }, []);

  return (
    <div>
      <h2>B2C Müşterileri & Özet</h2>
      {error && <p role="alert">{error}</p>}
      {data && (
        <div className="b2c-customer-summary">
          <p><strong>{data.customerCount}</strong> müşteri</p>
          <p><strong>{data.orderCount}</strong> sipariş</p>
          <p><strong>{money(data.orderTotal)} TL</strong> ciro</p>
        </div>
      )}
      <div className="table-scroll">
        <table id="b2c-customers">
          <thead>
            <tr>
              <th>Ad</th>
              <th>E-posta</th>
              <th>Telefon</th>
              <th>Tip</th>
              <th>Kayıt</th>
              <th>Sipariş</th>
              <th>Toplam</th>
            </tr>
          </thead>
          <tbody>
            {(data?.customers ?? []).length === 0 && <tr><td colSpan={7}>Müşteri yok.</td></tr>}
            {(data?.customers ?? []).map(row => (
              <tr key={row.id}>
                <td>{row.fullName}</td>
                <td>{row.email}</td>
                <td>{row.phone || '—'}</td>
                <td>{row.isCorporate ? 'Kurumsal' : 'Bireysel'}</td>
                <td>{new Date(row.createdAt).toLocaleDateString('tr-TR')}</td>
                <td>{row.orderCount}</td>
                <td>{money(row.orderTotal)} TL</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
