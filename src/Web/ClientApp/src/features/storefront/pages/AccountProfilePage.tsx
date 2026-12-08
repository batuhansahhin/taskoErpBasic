import { useEffect, useState, type FormEvent } from 'react';
import { Link, Navigate } from 'react-router-dom';
import { errorText } from '../../../shared/api/httpClient';
import {
  getStorefrontProfile,
  readStorefrontSession,
  updateStorefrontProfile,
  type StorefrontProfile,
} from '../api/storefrontAccountApi';

export function AccountProfilePage() {
  const session = readStorefrontSession();
  const [profile, setProfile] = useState<StorefrontProfile | null>(null);
  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [error, setError] = useState('');
  const [saved, setSaved] = useState('');

  useEffect(() => {
    if (!session) return;
    getStorefrontProfile().then(setProfile).catch(reason => setError(errorText(reason)));
  }, [session?.accessToken]);

  if (!session) return <Navigate to="/giris" replace />;
  if (!profile) return <p>Profil yükleniyor…</p>;

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setError('');
    setSaved('');
    try {
      const next = await updateStorefrontProfile({
        fullName: profile.fullName,
        phone: profile.phone,
        isCorporate: profile.isCorporate,
        taxId: profile.taxId,
        taxOffice: profile.taxOffice,
        companyTitle: profile.companyTitle,
        currentPassword: newPassword ? currentPassword : undefined,
        newPassword: newPassword || undefined,
      });
      setProfile(next);
      setCurrentPassword('');
      setNewPassword('');
      setSaved('Profil kaydedildi.');
    } catch (reason) {
      setError(errorText(reason));
    }
  };

  return (
    <section className="store-account">
      <h1>Profil</h1>
      {error && <p role="alert">{error}</p>}
      {saved && <p>{saved}</p>}
      <form className="store-account-form" onSubmit={submit}>
        <label>
          Ad soyad
          <input required maxLength={200} value={profile.fullName} onChange={event => setProfile({ ...profile, fullName: event.target.value })} />
        </label>
        <label>
          E-posta
          <input value={profile.email} disabled />
        </label>
        <label>
          Telefon
          <input maxLength={32} value={profile.phone || ''} onChange={event => setProfile({ ...profile, phone: event.target.value })} />
        </label>
        <fieldset>
          <legend>Fatura tipi</legend>
          <label>
            <input type="radio" checked={!profile.isCorporate} onChange={() => setProfile({ ...profile, isCorporate: false })} />
            Bireysel
          </label>
          <label>
            <input type="radio" checked={profile.isCorporate} onChange={() => setProfile({ ...profile, isCorporate: true })} />
            Kurumsal
          </label>
        </fieldset>
        {profile.isCorporate && (
          <>
            <label>
              Ünvan
              <input maxLength={200} value={profile.companyTitle || ''} onChange={event => setProfile({ ...profile, companyTitle: event.target.value })} />
            </label>
            <label>
              Vergi no
              <input maxLength={20} value={profile.taxId || ''} onChange={event => setProfile({ ...profile, taxId: event.target.value })} />
            </label>
            <label>
              Vergi dairesi
              <input maxLength={80} value={profile.taxOffice || ''} onChange={event => setProfile({ ...profile, taxOffice: event.target.value })} />
            </label>
          </>
        )}
        <h2>Şifre değiştir</h2>
        <label>
          Mevcut şifre
          <input type="password" value={currentPassword} onChange={event => setCurrentPassword(event.target.value)} />
        </label>
        <label>
          Yeni şifre
          <input type="password" minLength={6} value={newPassword} onChange={event => setNewPassword(event.target.value)} />
        </label>
        <button type="submit">Kaydet</button>
      </form>
      <Link to="/hesabim/siparislerim">Siparişlerim</Link>
    </section>
  );
}
