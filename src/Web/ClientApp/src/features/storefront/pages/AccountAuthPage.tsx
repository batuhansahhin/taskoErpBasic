import { useState, type FormEvent } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { errorText } from '../../../shared/api/httpClient';
import { loginStorefrontCustomer, registerStorefrontCustomer } from '../api/storefrontAccountApi';
import { syncFavoritesAfterAuth } from '../favorites';

export function AccountAuthPage() {
  const navigate = useNavigate();
  const [mode, setMode] = useState<'login' | 'register'>('login');
  const [error, setError] = useState('');
  const [form, setForm] = useState({ fullName: '', email: '', phone: '', password: '' });

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setError('');
    try {
      if (mode === 'login') {
        await loginStorefrontCustomer({ email: form.email, password: form.password });
      } else {
        await registerStorefrontCustomer({
          fullName: form.fullName,
          email: form.email,
          phone: form.phone || undefined,
          password: form.password,
        });
      }
      await syncFavoritesAfterAuth();
      navigate('/hesabim/siparislerim');
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  return (
    <section className="store-account">
      <h1>{mode === 'login' ? 'Giriş Yap' : 'Üye Ol'}</h1>
      <p className="store-account-lead">Vitrin hesabınız ERP yönetim girişinden tamamen ayrıdır.</p>
      {error && <p role="alert">{error}</p>}
      <form onSubmit={submit} className="store-account-form">
        {mode === 'register' && (
          <>
            <label>
              Ad soyad
              <input required maxLength={200} value={form.fullName} onChange={event => setForm(current => ({ ...current, fullName: event.target.value }))} />
            </label>
            <label>
              Telefon
              <input maxLength={32} value={form.phone} onChange={event => setForm(current => ({ ...current, phone: event.target.value }))} />
            </label>
          </>
        )}
        <label>
          E-posta
          <input required type="email" maxLength={200} value={form.email} onChange={event => setForm(current => ({ ...current, email: event.target.value }))} />
        </label>
        <label>
          Şifre
          <input required type="password" minLength={6} maxLength={100} value={form.password} onChange={event => setForm(current => ({ ...current, password: event.target.value }))} />
        </label>
        <button type="submit">{mode === 'login' ? 'Giriş yap' : 'Üye ol'}</button>
      </form>
      <p>
        {mode === 'login' ? (
          <>Hesabınız yok mu? <button type="button" className="store-link-button" onClick={() => setMode('register')}>Üye olun</button></>
        ) : (
          <>Zaten üye misiniz? <button type="button" className="store-link-button" onClick={() => setMode('login')}>Giriş yapın</button></>
        )}
      </p>
      <Link to="/">Vitrine dön</Link>
    </section>
  );
}
