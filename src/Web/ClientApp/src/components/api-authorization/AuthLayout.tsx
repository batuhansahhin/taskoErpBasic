import { type ReactNode, useState } from 'react';
import { Boxes, Eye, EyeOff, Layers, Lock, Store, Wallet } from 'lucide-react';
import './auth.css';

const features = [
  { icon: Boxes, title: 'Stok ve depo', text: 'Stok kartı, giriş, sayım ve envanter maliyeti.' },
  { icon: Store, title: 'Satış kanalları', text: 'Mağaza, B2C vitrin ve pazaryeri siparişleri.' },
  { icon: Wallet, title: 'Cari ve finans', text: 'Müşteri, tedarikçi, kasa, banka ve ekstre.' },
];

/** Panel giriş ve parola ekranlarının ortak iki panelli düzeni. */
export function AuthLayout({ title, subtitle, children }: { title: string; subtitle: string; children: ReactNode }) {
  return (
    <div className="tasko-auth">
      <aside className="tasko-auth-brand" aria-hidden="true">
        <div className="tasko-auth-logo">
          <span className="tasko-auth-logo-mark"><Layers size={20} strokeWidth={2.4} /></span>
          <span className="tasko-auth-logo-text">
            <strong>Tasko</strong>
            <small>ERP Basic</small>
          </span>
        </div>
        <div className="tasko-auth-pitch">
          <h1>Mağazanızı, vitrininizi ve pazaryeri satışlarınızı tek yerden yönetin.</h1>
          <ul>
            {features.map(({ icon: Icon, title: featureTitle, text }) => (
              <li key={featureTitle}>
                <span className="tasko-auth-feature-icon"><Icon size={18} /></span>
                <span>
                  <strong>{featureTitle}</strong>
                  <small>{text}</small>
                </span>
              </li>
            ))}
          </ul>
        </div>
        <small className="tasko-auth-footer">© 2026 Tasko · ERP Basic</small>
      </aside>
      <main className="tasko-auth-panel">
        <div className="tasko-auth-card">
          <h2>{title}</h2>
          <p className="tasko-auth-subtitle">{subtitle}</p>
          {children}
        </div>
      </main>
    </div>
  );
}

type PasswordFieldProps = {
  id: string;
  label: string;
  value: string;
  onChange: (value: string) => void;
  autoComplete: string;
  invalid?: boolean;
  describedBy?: string;
  minLength?: number;
};

/** Kilit ikonlu, göster/gizle düğmeli parola alanı. */
export function AuthPasswordField({ id, label, value, onChange, autoComplete, invalid, describedBy, minLength }: PasswordFieldProps) {
  const [visible, setVisible] = useState(false);
  return (
    <div>
      <label className="tasko-auth-label" htmlFor={id}>{label}</label>
      <div className="tasko-auth-field" data-invalid={invalid || undefined}>
        <Lock size={16} aria-hidden="true" />
        <input
          id={id}
          type={visible ? 'text' : 'password'}
          autoComplete={autoComplete}
          required
          minLength={minLength}
          value={value}
          onChange={event => onChange(event.target.value)}
          aria-invalid={invalid || undefined}
          aria-describedby={describedBy}
        />
        <button
          type="button"
          className="tasko-auth-eye"
          onClick={() => setVisible(current => !current)}
          aria-label={visible ? 'Parolayı gizle' : 'Parolayı göster'}
          aria-pressed={visible}
        >
          {visible ? <EyeOff size={16} aria-hidden="true" /> : <Eye size={16} aria-hidden="true" />}
        </button>
      </div>
    </div>
  );
}
