import type { ReactNode } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { clearB2BSession, readB2BSession } from './api/b2bApi';

export function B2BLayout({ children }: { children: ReactNode }) {
  const navigate = useNavigate();
  const session = readB2BSession();

  return (
    <div className="storefront b2b-portal" data-coreui-theme="light">
      <header className="store-top">
        <Link className="store-brand" to="/bayi">Bayi Portalı</Link>
        <span className="b2b-dealer">{session ? `${session.name} · ${session.dealerLoginCode}` : 'Toptan satış'}</span>
        {session && (
          <button
            type="button"
            className="secondary"
            onClick={() => {
              clearB2BSession();
              navigate('/bayi/giris');
            }}
          >
            Çıkış
          </button>
        )}
      </header>
      <main>{children}</main>
    </div>
  );
}
