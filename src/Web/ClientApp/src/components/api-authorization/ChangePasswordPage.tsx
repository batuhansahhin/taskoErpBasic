import { type FormEvent, useState } from 'react';
import { Navigate, useNavigate } from 'react-router-dom';
import { panelPath } from '../../app/surfaces';
import { changeOwnPassword } from '../../features/auth/api/authApi';
import { errorText } from '../../shared/api/httpClient';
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
    <article>
      <h2>Parolanızı Değiştirin</h2>
      <p>
        {mustChangePassword
          ? 'Geçici veya varsayılan parolayla giriş yaptınız. Panele geçmeden önce yeni bir parola belirleyin.'
          : 'Yeni parolanızı belirleyin.'}
      </p>
      <form onSubmit={submit}>
        <label htmlFor="current-password">Mevcut parola</label>
        <input type="password" id="current-password" autoComplete="current-password" required value={current} onChange={event => setCurrent(event.target.value)} />
        <label htmlFor="new-password">Yeni parola</label>
        <input type="password" id="new-password" autoComplete="new-password" required minLength={6} value={next} onChange={event => setNext(event.target.value)} />
        <small>En az 6 karakter; büyük harf, küçük harf, rakam ve sembol (ör. !) içermeli.</small>
        <label htmlFor="repeat-password">Yeni parola (tekrar)</label>
        <input type="password" id="repeat-password" autoComplete="new-password" required value={repeat} onChange={event => setRepeat(event.target.value)} />
        {error && <small role="alert">{error}</small>}
        <button type="submit" disabled={busy}>Parolayı Değiştir</button>
        <button type="button" onClick={leave} style={{ marginTop: '0.5rem' }}>Çıkış Yap</button>
      </form>
    </article>
  );
}
