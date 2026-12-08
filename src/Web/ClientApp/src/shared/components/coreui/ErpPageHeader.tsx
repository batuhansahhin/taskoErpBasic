import { useEffect, useState, type ReactNode } from 'react';
import { CButton } from '@coreui/react';
import { Star } from 'lucide-react';
import { useLocation } from 'react-router-dom';
import { readFavorites, toggleFavorite } from '../../../app/favorites';

type ErpPageHeaderProps = {
  icon: ReactNode;
  title: string;
  subtitle?: string;
  actions?: ReactNode;
  /** Favori yıldızı başlık barının sağında, aksiyonlarla aynı hizada durur. */
  favorite?: boolean;
};

function FavoriteToggle() {
  const { pathname } = useLocation();
  const [saved, setSaved] = useState(() => readFavorites().includes(pathname));

  useEffect(() => {
    const refresh = () => setSaved(readFavorites().includes(pathname));
    refresh();
    window.addEventListener('tasko-favorites', refresh);
    return () => window.removeEventListener('tasko-favorites', refresh);
  }, [pathname]);

  return (
    <CButton
      id="page-favorite"
      type="button"
      size="sm"
      color="light"
      className={saved ? 'tasko-fav-icon-btn is-saved' : 'tasko-fav-icon-btn'}
      aria-pressed={saved}
      title={saved ? 'Favorilerden çıkar' : 'Favorilere ekle'}
      aria-label={saved ? 'Favorilerden çıkar' : 'Favorilere ekle'}
      onClick={() => toggleFavorite(pathname)}
    >
      <Star size={15} fill={saved ? 'currentColor' : 'none'} aria-hidden="true" />
    </CButton>
  );
}

export function ErpPageHeader({ icon, title, subtitle, actions, favorite = true }: ErpPageHeaderProps) {
  return (
    <header className="tasko-page-header">
      <div className="tasko-page-header-left">
        <span className="tasko-page-header-icon" aria-hidden="true">
          {icon}
        </span>
        <div>
          <h2 className="mb-0">{title}</h2>
          {subtitle && <small className="text-body-secondary">{subtitle}</small>}
        </div>
      </div>
      {(actions || favorite) && (
        <div className="tasko-page-header-actions">
          {actions}
          {favorite && <FavoriteToggle />}
        </div>
      )}
    </header>
  );
}
