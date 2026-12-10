import { type FormEvent, useState } from 'react';
import { Navigate, useNavigate } from 'react-router-dom';
import { panelPath } from '../../app/surfaces';
import { changeOwnPassword } from '../../features/auth/api/authApi';
import { errorText } from '../../shared/api/httpClient';
import { AuthLayout, AuthPasswordField } from './AuthLayout';
import { useAuth } from './AuthContext';

/** Sprint 7.11: geçici veya varsayılan parolayla giren personel panelden önce parolasını değiştirir. */
export function ChangePasswordPage() {
  const { isAuthenticated, isLoading, mustChangePassword, refreshMe, logout } = useAuth();
  const navigate = useNavigate();
  const [current, setCurrent] = useState('');
  const [next, setNext] = useState('');
  const [repeat, setRepeat] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  if (isLoading) return null;
  if (!isAuthenticated) return <Navigate to={panelPath('/login')} replace />;

  const submit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (next !== repeat) {
      setError('Yeni parolalar aynı değil.');
      return;
    }
    setBusy(true);
    setError('');
    try {
      await changeOwnPassword(current, next);
      await refreshMe();
      navigate(panelPath(), { replace: true });
    } catch (reason) {
      setError(errorText(reason));
    } finally {
      setBusy(false);
    }
  };

  const leave = async () => {
    await logout();
    navigate(panelPath('/login'), { replace: true });
  };

  return (
    <AuthLayout
      title="Parolanızı değiştirin"
      subtitle={mustChangePassword
        ? 'Geçici veya varsayılan parolayla giriş yaptınız. Panele geçmeden önce yeni bir parola belirleyin.'
        : 'Yeni parolanızı belirleyin.'}
    >
      <form className="tasko-auth-form" onSubmit={submit}>
        <AuthPasswordField id="current-password" label="Mevcut parola" autoComplete="current-password" value={current} onChange={setCurrent} />
        <div>
          <AuthPasswordField id="new-password" label="Yeni parola" autoComplete="new-password" minLength={6} value={next} onChange={setNext} describedBy="new-password-hint" />
          <small id="new-password-hint" className="tasko-auth-hint">En az 6 karakter; büyük harf, küçük harf, rakam ve sembol (ör. !) içermeli.</small>
        </div>
        <AuthPasswordField id="repeat-password" label="Yeni parola (tekrar)" autoComplete="new-password" value={repeat} onChange={setRepeat} />
        {error && <p className="tasko-auth-error" role="alert">{error}</p>}
        <button type="submit" className="tasko-auth-submit" disabled={busy}>Parolayı değiştir</button>
        <button type="button" className="tasko-auth-link" onClick={leave}>Çıkış yap</button>
      </form>
    </AuthLayout>
  );
}
