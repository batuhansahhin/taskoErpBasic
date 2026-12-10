import { type FormEvent, useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { Mail } from 'lucide-react';
import { panelPath } from '../../app/surfaces';
import { isString, readPreference, removePreference, writePreference } from '../../shared/storage/preferences';
import { AuthLayout, AuthPasswordField } from './AuthLayout';
import { useAuth } from './AuthContext';

const REMEMBERED_EMAIL = 'auth.rememberedEmail';

export function LoginPage() {
  const remembered = readPreference(REMEMBERED_EMAIL, '', isString);
  const [email, setEmail] = useState(remembered);
  const [password, setPassword] = useState('');
  const [remember, setRemember] = useState(Boolean(remembered));
  const [invalid, setInvalid] = useState(false);
  const [busy, setBusy] = useState(false);
  const [forgotOpen, setForgotOpen] = useState(false);
  const { login } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setBusy(true);
    try {
      const mustChange = await login(email, password);
      // Yalnız e-posta saklanır; parola hiçbir yerde tutulmaz.
      if (remember) writePreference(REMEMBERED_EMAIL, email.trim());
      else removePreference(REMEMBERED_EMAIL);
      const state = location.state as { returnUrl?: string } | null;
      navigate(mustChange ? panelPath('/parola-degistir') : state?.returnUrl || panelPath(), { replace: true });
    } catch {
      setInvalid(true);
    } finally {
      setBusy(false);
    }
  };

  const change = (setter: (value: string) => void) => (value: string) => {
    setInvalid(false);
    setter(value);
  };

  return (
    <AuthLayout title="Hoş geldiniz" subtitle="Devam etmek için hesabınıza giriş yapın.">
      <form className="tasko-auth-form" onSubmit={handleSubmit}>
        <div>
          <label className="tasko-auth-label" htmlFor="email">E-posta</label>
          <div className="tasko-auth-field" data-invalid={invalid || undefined}>
            <Mail size={16} aria-hidden="true" />
            <input
              type="email"
              id="email"
              autoComplete="username"
              required
              autoFocus={!remembered}
              value={email}
              onChange={event => change(setEmail)(event.target.value)}
              aria-invalid={invalid || undefined}
              aria-describedby={invalid ? 'login-error' : undefined}
            />
          </div>
        </div>
        <AuthPasswordField
          id="password"
          label="Şifre"
          autoComplete="current-password"
          value={password}
          onChange={change(setPassword)}
          invalid={invalid}
          describedBy={invalid ? 'login-error' : undefined}
        />
        <div className="tasko-auth-row">
          <label htmlFor="remember-email">
            <input id="remember-email" type="checkbox" checked={remember} onChange={event => setRemember(event.target.checked)} />
            E-postamı hatırla
          </label>
          <button
            type="button"
            className="tasko-auth-link"
            aria-expanded={forgotOpen}
            aria-controls="forgot-help"
            onClick={() => setForgotOpen(current => !current)}
          >
            Şifremi unuttum
          </button>
        </div>
        {forgotOpen && (
          <p id="forgot-help" className="tasko-auth-note" role="note">
            Firmanızın yöneticisinden parola sıfırlaması isteyin. Yönetici size geçici parola verir; ilk girişte yeni parolanızı belirlersiniz.
          </p>
        )}
        {invalid && <p id="login-error" className="tasko-auth-error" role="alert">E-posta veya parola hatalı.</p>}
        <button type="submit" className="tasko-auth-submit" disabled={busy}>{busy ? 'Giriş yapılıyor…' : 'Giriş yap'}</button>
        <p className="tasko-auth-hint mb-0">Hesabınız yoksa firmanızın yöneticisinden personel kaydı isteyin.</p>
      </form>
    </AuthLayout>
  );
}
