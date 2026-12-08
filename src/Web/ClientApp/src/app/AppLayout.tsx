import { useEffect, useState, type ReactNode } from 'react';
import { CContainer, CFooter } from '@coreui/react';
import { Layers, Star } from 'lucide-react';
import { useLocation } from 'react-router-dom';
import { NavMenu } from '../components/NavMenu';
import { SideMenu } from '../components/SideMenu';
import { pageFor, readFavorites, toggleFavorite } from './favorites';
import { readCollapsed, writeCollapsed } from './menuState';
import { isBareShellPath, isPanelAuthPath, isPanelPath } from './surfaces';

function PageFavorite() {
  const { pathname } = useLocation();
  const page = pageFor(pathname, import.meta.env.DEV);
  const [saved, setSaved] = useState(readFavorites().includes(pathname));

  useEffect(() => {
    const refresh = () => setSaved(readFavorites().includes(pathname));
    refresh();
    window.addEventListener('tasko-favorites', refresh);
    return () => window.removeEventListener('tasko-favorites', refresh);
  }, [pathname]);

  if (!page) return null;

  return (
    <button
      id="page-favorite"
      type="button"
      className={saved ? 'page-favorite saved' : 'page-favorite'}
      aria-pressed={saved}
      title={saved ? 'Favorilerden çıkar' : 'Favorilere ekle'}
      onClick={() => toggleFavorite(pathname)}
    >
      <Star size={15} fill={saved ? 'currentColor' : 'none'} aria-hidden="true" />
      {saved ? 'Favorilerde' : 'Favoriye ekle'}
    </button>
  );
}

export function AppLayout({ children }: { children: ReactNode }) {
  const { pathname } = useLocation();
  const bare = isBareShellPath(pathname);
  const showPanelChrome = isPanelPath(pathname) && !isPanelAuthPath(pathname);
  const [sidebarNarrow, setSidebarNarrow] = useState<boolean>(() => readCollapsed());
  const [sidebarVisible, setSidebarVisible] = useState<boolean>(true);

  const toggleSidebar = () => {
    if (window.innerWidth < 992) {
      setSidebarVisible(v => !v);
      return;
    }
    setSidebarNarrow(current => {
      const next = !current;
      writeCollapsed(next);
      return next;
    });
  };

  if (!showPanelChrome) {
    return (
      <div className={bare ? 'app-shell app-shell-bare' : 'app-shell'}>
        <main>{children}</main>
      </div>
    );
  }

  const hideTopFavorite = pathname.startsWith('/panel/stok/kartlar');

  return (
    <div className="tasko-cui-shell">
      <SideMenu
        narrow={sidebarNarrow}
        visible={sidebarVisible}
        onVisibleChange={setSidebarVisible}
        onExpand={() => {
          setSidebarNarrow(false);
          writeCollapsed(false);
        }}
      />
      <div className="wrapper tasko-cui-wrapper">
        <NavMenu collapsed={sidebarNarrow} onToggleCollapse={toggleSidebar} />
        <main className="body tasko-cui-body">
          <CContainer fluid>
            {!hideTopFavorite && (
              <div className="panel-content-top">
                <PageFavorite />
              </div>
            )}
            {children}
          </CContainer>
        </main>
        <CFooter className="tasko-cui-footer">
          <div className="tasko-footer-brand">
            <span className="tasko-footer-icon" aria-hidden="true">
              <Layers size={13} strokeWidth={2.4} />
            </span>
            <strong>Tasko</strong>
            <span>Lite ERP</span>
          </div>
          <small>© {new Date().getFullYear()} Tasko ERP. Tüm hakları saklıdır.</small>
        </CFooter>
      </div>
    </div>
  );
}
