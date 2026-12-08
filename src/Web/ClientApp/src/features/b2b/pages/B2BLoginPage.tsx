import { useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { errorText } from '../../../shared/api/httpClient';
import { loginB2B } from '../api/b2bApi';

export function B2BLoginPage() {
  const navigate = useNavigate();
  const [code, setCode] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setSaving(true);
    setError('');
    try {
      await loginB2B(code.trim(), password);
      navigate('/bayi');
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setSaving(false);
    }
  };

  return (
    <section className="store-checkout">
      <h1>Bayi girişi</h1>
      {error && <p role="alert">{error}</p>}
      <form onSubmit={submit}>
        <label>
          Giriş kodu
          <input id="b2b-login-code" value={code} maxLength={50} onChange={event => setCode(event.target.value)} required />
        </label>
        <label>
          Şifre
          <input id="b2b-login-password" type="password" value={password} onChange={event => setPassword(event.target.value)} required />
        </label>
        <button type="submit" disabled={saving}>Giriş yap</button>
      </form>
    </section>
  );
}
