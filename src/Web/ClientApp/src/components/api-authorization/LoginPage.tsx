import { type ChangeEvent, type FormEvent, useState } from 'react';
import { useNavigate, useLocation } from 'react-router-dom';
import { panelPath } from '../../app/surfaces';
import { useAuth } from './AuthContext';

export function LoginPage() {
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [invalid, setInvalid] = useState(false);
  const [busy, setBusy] = useState(false);
  const { login } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();

  const handleSubmit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    setBusy(true);
    try {
      const mustChange = await login(email, password);
      const state = location.state as { returnUrl?: string } | null;
      navigate(mustChange ? panelPath('/parola-degistir') : state?.returnUrl || panelPath(), { replace: true });
    } catch {
      setInvalid(true);
    } finally {
      setBusy(false);
    }
  };

  const handleChange = (setter: (value: string) => void) => (e: ChangeEvent<HTMLInputElement>) => {
    setInvalid(false);
    setter(e.target.value);
  };

  return (
    <article>
      <h2>Giriş Yap</h2>
      <form onSubmit={handleSubmit}>
        <label htmlFor="email">E-posta</label>
        <input type="email" id="email" autoComplete="username" required
          value={email} onChange={handleChange(setEmail)}
          aria-invalid={invalid || undefined}
          aria-describedby={invalid ? 'login-error' : undefined} />
        <label htmlFor="password">Parola</label>
        <input type="password" id="password" autoComplete="current-password" required
          value={password} onChange={handleChange(setPassword)}
          aria-invalid={invalid || undefined}
          aria-describedby={invalid ? 'login-error' : undefined} />
        {invalid && <small id="login-error">E-posta veya parola hatalı.</small>}
        <button type="submit" disabled={busy}>Giriş Yap</button>
        <p style={{ marginTop: '1rem' }}>Hesabınız yoksa firmanızın yöneticisinden personel kaydı isteyin.</p>
      </form>
    </article>
  );
}
